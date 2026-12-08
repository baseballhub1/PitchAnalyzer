using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PitchAnalyzer.Core.Dashboard;
using PitchAnalyzer.Core.Models;
using UnityEngine;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity
{
    // Runtime binding preserves serialized references in the Stage 1–7 scene.
    // Unity compilation, rendering and VideoPlayer timing still require Editor validation.
    public sealed class DashboardUI : MonoBehaviour
    {
        private AppController app;
        private VideoSlotController a, b;
        private Transform root, body, legacy, content;
        private Text notice;
        private Font font;
        private DashboardDocument data;
        private ComparisonResult shown;
        private object ballA, ballB;
        private AnalysisHistoryStore history;
        private AnalysisRecord currentRecord;
        private readonly List<Button> menus = new List<Button>();
        private string page = "홈";
        private bool filtered, historical, playing, skeleton=true, ball=true, trail=true, angles;
        private float speed=1, zoom=1;
        private SyncPlan sync;
        private double startPosition, elapsed;
        private string selectedA, selectedB;
        private InputField nameInput, notesInput;
        private readonly string[] pages = { "홈", "영상 업로드", "투구 비교", "관절 분석", "야구공 분석", "종합 리포트", "분석 기록", "설정" };

        public void Configure(AppController owner, VideoSlotController slotA, VideoSlotController slotB, Transform results)
        {
            if (root) return;
            app=owner;a=slotA;b=slotB;legacy=results;content=results.parent;
            font=results.GetComponentInChildren<Text>(true).font;
            history=new AnalysisHistoryStore(Path.Combine(Application.persistentDataPath,"AnalysisHistory"));
            root=Panel("Stage 8 Dashboard",content);root.SetSiblingIndex(1);
            Label(root,"PITCH LAB · 전문 투구 비교 / 2D 투영 측정",55,30);
            var navigation=new GameObject("Navigation",typeof(RectTransform),typeof(GridLayoutGroup));navigation.transform.SetParent(root,false);var nav=navigation.transform;var grid=navigation.GetComponent<GridLayoutGroup>();grid.cellSize=new Vector2(225,60);grid.spacing=new Vector2(8,8);grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;grid.constraintCount=2;
            nav.gameObject.AddComponent<LayoutElement>().preferredHeight=272;
            foreach(var title in pages){string target=title;menus.Add(Button(nav,title,()=>Navigate(target)));}
            notice=Label(root,"분석 결과 대기 · Unity 미검증 UI",100,20);
            body=Panel("Page",root);Navigate(page);
        }
        private void Update()
        {
            if (!app || !root) return;
            if (shown!=app.LastResult || ballA!=a.BallResult || ballB!=b.BallResult)
            {
                Pause();shown=app.LastResult;ballA=a.BallResult;ballB=b.BallResult;historical=false;currentRecord=null;
                data=shown==null||app.VideoA==null||app.VideoB==null?null:
                    DashboardBuilder.Build(app.VideoA,shown.A,app.VideoB,shown.B,a.BallTrack,a.BallResult,b.BallTrack,b.BallResult,filtered,
                        a.SelectedPath??"synthetic-A",b.SelectedPath??"synthetic-B",a.BallAlignmentConfirmed,b.BallAlignmentConfirmed);
                Navigate(page);
            }
            if (!playing || sync==null) return;
            elapsed+=Time.unscaledDeltaTime*speed;
            double target=startPosition+elapsed*sync.positionPerPlaybackSecond;
            if(target>sync.maximum||!a.Player.isPlaying||!b.Player.isPlaying){Pause();return;}
            var sample=sync.samples.FirstOrDefault(s=>s.position>=target);
            if(sample?.timeA==null||sample.timeB==null){Pause();return;}
            // Avoid repeated exact-frame FFmpeg decodes during playback. Correct decoder drift using PTS.
            if(Math.Abs(a.Player.time-sample.timeA.Value)>.08)a.Player.time=sample.timeA.Value;
            if(Math.Abs(b.Player.time-sample.timeB.Value)>.08)b.Player.time=sample.timeB.Value;
        }
        private void Navigate(string target)
        {
            Pause();page=target;
            for(int i=body.childCount-1;i>=0;i--){body.GetChild(i).gameObject.SetActive(false);Destroy(body.GetChild(i).gameObject);}
            foreach(var menu in menus)
            {
                string title=menu.GetComponentInChildren<Text>().text;
                menu.interactable=title!="야구공 분석"||data!=null&&(data.a.hasBall||data.b.hasBall);
                menu.GetComponent<Image>().color=title==page?new Color(.1f,.32f,.35f):new Color(.1f,.15f,.23f);
            }
            bool video=page=="영상 업로드"||page=="투구 비교";
            a.transform.parent.gameObject.SetActive(video);
            var actions=content.Find("Analysis");if(actions)actions.gameObject.SetActive(page=="홈"||page=="영상 업로드");
            legacy.gameObject.SetActive(page=="설정");
            Label(body,page,55,30);
            if(page=="영상 업로드"){Label(body,"기존 MP4 업로드·투구 손·회전·반전·분석 버튼을 사용하세요. 공 JSON은 설정 화면에서 원본 SHA-256을 확인한 뒤 연결합니다.",130);return;}
            if(page=="설정")
            {
                Button(body,filtered?"보정 좌표 사용 중 → 원본":"원본 좌표 사용 중 → 보정",()=>{filtered=!filtered;shown=null;});
                Label(body,"아래 기존 6·7단계 설정에서 거리/시간 보정과 수동 이벤트를 지정하세요. 점수는 정확도 확률이 아닙니다.",110);return;
            }
            if(page=="분석 기록"){HistoryPage();return;}
            if(data==null){Label(body,"홈 또는 영상 업로드에서 분석을 실행하세요. 기존 기록은 분석 기록에서 열 수 있습니다.",110);return;}
            notice.text=(data.synthetic?"가상 데이터 · ":"실제 관절 입력 · ")+data.notice+" "+data.cameraWarning;
            if(page=="홈")
            {foreach(var m in data.metrics.Where(m=>m.summary))MetricCard(m);Charts(c=>c.id=="elbow"||c.id=="release");Timeline();}
            if(page=="관절 분석")Charts(c=>c.group=="joints");
            if(page=="야구공 분석")Charts(c=>c.group=="ball");
            if(page=="투구 비교"){ComparisonControls();Timeline();Charts(c=>c.group=="compare");}
            if(page=="종합 리포트")
            {
                Label(body,data.createdUtc+" · A "+data.a.videoFileName+" / B "+data.b.videoFileName+" · "+data.a.hand+" / "+data.b.hand,100);
                Button(body,"익명 HTML · CSV · JSON 리포트 내보내기",Export);
                foreach(var m in data.metrics)MetricCard(m);
            }
        }
        private void MetricCard(DashboardMetric m)
        {
            var card=Panel(m.id,body);card.gameObject.AddComponent<Image>().color=new Color(.07f,.11f,.17f);
            Label(card,m.label,45,24);
            Label(card,"A "+Value(m.a)+"\nB "+Value(m.b)+"\n차이 B−A "+Value(m.difference),160,21);
        }
        private static string Value(DisplayValue v)=> (v.value.HasValue?v.value.Value.ToString("F2")+" "+v.unit:"측정 불가")+
            " · "+v.status+" · 근거 "+(v.confidence?.ToString("F2")??"없음")+" "+v.reason;
        private void Charts(Func<DashboardChart,bool> match)
        {
            foreach(var c in data.charts.Where(match))
            {
                Label(body,c.title+" · A 청록 / B 주황 · 보간 점선\nX "+c.xLabel+" / Y "+c.yLabel,90,22);
                var points=c.series.SelectMany(s=>s.points).Where(p=>p.y.HasValue).ToArray();
                Label(body,points.Length==0?"측정 가능한 구간이 없습니다.":
                    $"X [{points.Min(p=>p.x):F3}, {points.Max(p=>p.x):F3}] / Y [{points.Min(p=>p.y):F3}, {points.Max(p=>p.y):F3}] · 각 영상의 시간 축",65,18);
                var obj=new GameObject(c.id,typeof(RectTransform),typeof(CanvasRenderer),typeof(LayoutElement),typeof(DashboardChartGraphic));obj.transform.SetParent(body,false);
                obj.GetComponent<LayoutElement>().preferredHeight=240;var graph=obj.GetComponent<DashboardChartGraphic>();graph.raycastTarget=false;graph.Bind(c);
                if(c.warning.Length>0)Label(body,c.warning,100,18);
            }
        }
        private void Timeline()
        {
            foreach(var pair in new[]{(slot:a,model:data.a,label:"A"),(slot:b,model:data.b,label:"B")})
                foreach(var e in pair.model.events)
                {
                    var captured=e;var slot=pair.slot;
                    var button=Button(body,pair.label+" "+e.phase+" · "+(e.frame.HasValue?$"{e.frame}번 / {e.time:F3}s":"측정 불가")+" · "+e.status+" · 근거 "+(e.confidence?.ToString("F2")??"없음"),()=>
                    {Pause();notice.text=slot.DashboardSeekFrame(captured.frame.Value)?"원본 이벤트 프레임을 불러옵니다.":"현재 원본 영상과 분석 프레임이 준비되지 않았습니다.";});
                    button.interactable=!historical&&e.frame.HasValue&&slot.SelectedPath!=null;
                }
        }
        private void ComparisonControls()
        {
            Button(body,"A/B 동시 정지",Pause);Button(body,"스켈레톤 "+skeleton,()=>{skeleton=!skeleton;a.SetSkeletonVisible(skeleton);b.SetSkeletonVisible(skeleton);Navigate(page);});
            Button(body,"공 위치 "+ball,()=>{ball=!ball;Layers();Navigate(page);});Button(body,"공 궤적 "+trail,()=>{trail=!trail;Layers();Navigate(page);});
            Button(body,"현재 관절 각도 "+angles,()=>{angles=!angles;a.SetAnglesVisible(angles);b.SetAnglesVisible(angles);Navigate(page);});
            Button(body,"확대 "+zoom.ToString("F1")+"×",()=>{zoom=zoom>=3?1:zoom+.5f;a.SetDashboardZoom(zoom);b.SetDashboardZoom(zoom);Navigate(page);});
            foreach(float value in new[]{.25f,.5f,1f,2f}){float rate=value;Button(body,"속도 "+rate+"×",()=>{Pause();speed=rate;notice.text="재생 속도 "+rate+"×";});}
            foreach(var plan in data.syncModes)
            {
                var captured=plan;var button=Button(body,plan.label+(plan.enabled?"":" · "+plan.reason),()=>{Pause();sync=captured;startPosition=sync.minimum;SeekSample(sync.samples[0]);notice.text=sync.label+" · 이벤트 누락 대체 없음";});
                button.interactable=plan.enabled&&!historical;
            }
            if(sync==null||!data.syncModes.Contains(sync))sync=data.syncModes.FirstOrDefault(p=>p.enabled);
            foreach(int percentage in new[]{0,25,50,75,100}){int pct=percentage;Button(body,"동기 구간 "+pct+"% 이동",()=>{Pause();if(sync==null||historical)return;var sample=sync.samples[(sync.samples.Count-1)*pct/100];startPosition=sample.position;SeekSample(sample);notice.text=sync.unit=="progress"?"전체 투구 진행률 비교 · 실제 시간 비교 아님":"기준 상대 시간 "+sample.position.ToString("F3")+"s";});}
            var play=Button(body,"A/B 동시 재생",()=>
            {
                if(sync==null||historical||!a.CanDashboardPlay||!b.CanDashboardPlay||!a.Player.canSetPlaybackSpeed||!b.Player.canSetPlaybackSpeed){notice.text="원본 영상과 지원되는 재생 속도가 필요합니다.";return;}
                var s=sync.samples.OrderBy(p=>Math.Abs(p.position-startPosition)).First();
                if(!s.timeA.HasValue||!s.timeB.HasValue)return;
                a.Player.time=s.timeA.Value;b.Player.time=s.timeB.Value;elapsed=0;playing=true;
                a.DashboardPlay(true,speed*(float)sync.rateMultiplierA);b.DashboardPlay(true,speed*(float)sync.rateMultiplierB);
            });play.interactable=!historical&&sync!=null&&a.CanDashboardPlay&&b.CanDashboardPlay;
            Label(body,"개별 재생·정지·프레임 이동은 각 영상의 기존 버튼을 사용하세요. 진행률 모드는 실제 시간 축을 바꿉니다. 기록을 연 뒤에는 원본 영상 정합성을 확인하기 전 재생 동기화를 제공하지 않습니다.",150,20);
        }
        private void SeekSample(SyncSample sample)
        {if(sample.frameA.HasValue)a.DashboardSeekFrame(sample.frameA.Value);if(sample.frameB.HasValue)b.DashboardSeekFrame(sample.frameB.Value);}
        private void Layers(){a.SetDashboardBallLayers(ball,trail);b.SetDashboardBallLayers(ball,trail);}
        private void Pause(){playing=false;if(a)a.DashboardPlay(false);if(b)b.DashboardPlay(false);}
        private void HistoryPage()
        {
            Label(body,"로컬 기기에 저장됩니다. 원본 영상은 기록에 복사하거나 서버로 업로드하지 않습니다.",100);
            nameInput=Input(body,"투수 이름 또는 사용자 지정 이름");notesInput=Input(body,"분석 메모");
            nameInput.text=currentRecord?.pitcherName??"";notesInput.text=currentRecord?.notes??"";
            var save=Button(body,"현재 분석 저장",()=>Guard(()=>
            {
                var manual=new Dictionary<string,int>();foreach(var x in a.ManualFrames)manual["A."+x.Key]=x.Value;foreach(var x in b.ManualFrames)manual["B."+x.Key]=x.Value;
                var record=currentRecord??new AnalysisRecord{analysisId=data.analysisId,createdUtc=data.createdUtc,dashboard=data,
                    settingsJson=DashboardJson.Write(new DashboardSessionSettings{filtered=filtered,algorithmSettingsJson=DashboardJson.Write(new PitchAnalyzer.Core.Analysis.AnalysisSettings()),a=DashboardInputSettings.Capture(app.VideoA,a.BallTrack),b=DashboardInputSettings.Capture(app.VideoB,b.BallTrack)}),
                    calibrationAJson=DashboardJson.Write(a.BallTrack?.calibration),calibrationBJson=DashboardJson.Write(b.BallTrack?.calibration),manualCorrectionsJson=DashboardJson.Write(manual)};
                record.pitcherName=nameInput.text;record.notes=notesInput.text;currentRecord=record;history.Save(record);notice.text="로컬 기록 저장 완료";Navigate(page);
            }));save.interactable=data!=null;
            foreach(var id in history.ListIds())
            {
                string selected=id;AnalysisRecord record;
                try{record=history.Load(id);}catch(IOException ex){Label(body,"기록 오류 "+ex.Message,80);continue;}
                Button(body,record.createdUtc+" · "+record.pitcherName+" · 열기",()=>Guard(()=>{Pause();currentRecord=history.Load(selected);data=currentRecord.dashboard;historical=true;Navigate("홈");}));
                Button(body,"이 기록의 A 선택 "+id.Substring(0,8),()=>{selectedA=selected;notice.text="A 기록 선택";});
                Button(body,"이 기록의 B 선택 "+id.Substring(0,8),()=>{selectedB=selected;notice.text="B 기록 선택";});
            }
            Button(body,"선택 기록 A/B 재비교",()=>Guard(()=>{var ra=history.Load(selectedA);var rb=history.Load(selectedB);data=DashboardBuilder.Recompare(ra.dashboard,rb.dashboard);currentRecord=new AnalysisRecord{analysisId=data.analysisId,createdUtc=data.createdUtc,dashboard=data,settingsJson=DashboardJson.Write(new[]{ra.settingsJson,rb.settingsJson}),calibrationAJson=ra.calibrationAJson,calibrationBJson=rb.calibrationBJson,manualCorrectionsJson=DashboardJson.Write(new[]{ra.manualCorrectionsJson,rb.manualCorrectionsJson})};historical=true;Navigate("홈");}));
        }
        private void Export()=>Guard(()=>
        {
            string folder=Path.Combine(Application.persistentDataPath,"Reports");Directory.CreateDirectory(folder);string prefix=Path.Combine(folder,"pitch-"+data.analysisId);
            File.WriteAllText(prefix+".html",DashboardReport.Html(data),new UTF8Encoding(false));File.WriteAllText(prefix+".csv",DashboardReport.Csv(data),new UTF8Encoding(true));
            File.WriteAllText(prefix+".json",DashboardJson.Write(DashboardJson.PublicReport(data)),new UTF8Encoding(false));notice.text="익명 리포트 저장: "+prefix;
        });
        private void Guard(Action action){try{action();}catch(Exception ex){notice.text="처리 실패 · "+ex.Message;}}
        private Transform Panel(string name,Transform parent)
        {var g=new GameObject(name,typeof(RectTransform),typeof(VerticalLayoutGroup));g.transform.SetParent(parent,false);var layout=g.GetComponent<VerticalLayoutGroup>();layout.spacing=9;layout.childControlHeight=layout.childControlWidth=true;layout.childForceExpandHeight=false;return g.transform;}
        private Text Label(Transform parent,string text,float height,int size=22)
        {var g=new GameObject("Label",typeof(RectTransform),typeof(CanvasRenderer),typeof(Text),typeof(LayoutElement));g.transform.SetParent(parent,false);g.GetComponent<LayoutElement>().preferredHeight=height;var t=g.GetComponent<Text>();t.font=font;t.text=text;t.fontSize=size;t.color=new Color(.9f,.94f,.98f);t.horizontalOverflow=HorizontalWrapMode.Wrap;t.raycastTarget=false;return t;}
        private Button Button(Transform parent,string text,UnityEngine.Events.UnityAction action)
        {var g=new GameObject("Action",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button),typeof(LayoutElement));g.transform.SetParent(parent,false);g.GetComponent<LayoutElement>().preferredHeight=70;g.GetComponent<Image>().color=new Color(.1f,.15f,.23f);var t=Label(g.transform,text,0,21);t.alignment=TextAnchor.MiddleCenter;t.rectTransform.anchorMin=Vector2.zero;t.rectTransform.anchorMax=Vector2.one;t.rectTransform.offsetMin=new Vector2(10,0);t.rectTransform.offsetMax=new Vector2(-10,0);var b=g.GetComponent<Button>();b.targetGraphic=g.GetComponent<Image>();b.onClick.AddListener(action);return b;}
        private InputField Input(Transform parent,string placeholder)
        {var g=new GameObject("Input",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(InputField),typeof(LayoutElement));g.transform.SetParent(parent,false);g.GetComponent<LayoutElement>().preferredHeight=70;g.GetComponent<Image>().color=new Color(.06f,.09f,.14f);var t=Label(g.transform,"",0,22);t.rectTransform.anchorMin=Vector2.zero;t.rectTransform.anchorMax=Vector2.one;t.rectTransform.offsetMin=new Vector2(10,0);t.rectTransform.offsetMax=new Vector2(-10,0);var input=g.GetComponent<InputField>();input.textComponent=t;input.characterLimit=4000;var hint=Label(g.transform,placeholder,0,20);hint.rectTransform.anchorMin=Vector2.zero;hint.rectTransform.anchorMax=Vector2.one;hint.rectTransform.offsetMin=new Vector2(10,0);hint.rectTransform.offsetMax=new Vector2(-10,0);input.placeholder=hint;return input;}
        private void OnDisable()=>Pause();
    }
}
