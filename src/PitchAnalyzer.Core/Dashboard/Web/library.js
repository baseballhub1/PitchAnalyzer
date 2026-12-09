const library=Object.create(null);
const libraryRoutes={club:'홈',players:'선수 관리',batch:'영상 분석',training:'훈련 기록',growth:'성장 분석'};
const libraryStyle=el('style','.library-form{display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));gap:12px;margin:12px 0}.library-form label{display:grid;gap:4px;align-content:start}.library-form input,.library-form select{min-width:0;width:100%}.library-form input[type=checkbox]{width:auto}.library-card{margin:12px 0}.library-list{display:grid;gap:8px}.library-chart svg{display:block;width:100%;max-height:270px}.library-chart circle{cursor:pointer}.library-chart circle:focus{stroke:white;stroke-width:3}aside{overflow:auto}.aside-note{position:static;margin-top:24px}');
document.head.append(libraryStyle);
for(const [id,label] of Object.entries(libraryRoutes)){
    const pane=el('section',undefined,'hidden');
    pane.id=id;$('history').after(pane);names[id]=label;library[id]=pane;
    const button=el('button',label);button.dataset.page=id;button.onclick=()=>navigate(id);$('nav').append(button);
}
$('nav').prepend($('nav').querySelector('[data-page=club]'));
library.club.innerHTML='<h2>선수와 최근 훈련</h2><div id="club-summary" class="grid"></div>';
library.players.innerHTML='<h2>선수 관리</h2><form id="player-form" class="panel"><h3>선수 프로필</h3><div id="player-fields" class="library-form"></div><div class="toolbar"><button class="button-primary">선수 저장</button><button id="player-reset" type="button">새 프로필</button></div></form><div id="player-list" class="library-list library-card"></div><div id="player-paging" class="toolbar"></div>';
library.training.innerHTML='<h2>훈련 기록</h2><div id="training-select" class="library-form"></div><form id="session-form" class="panel"><h3>훈련 세션 생성</h3><div id="session-fields" class="library-form"></div><button>세션 저장</button></form><div id="session-list" class="library-list library-card"></div><div id="session-paging" class="toolbar"></div><div id="training-save" class="panel library-card"><h3>투구 저장 및 가져오기</h3><div id="pitch-fields" class="library-form"></div><div class="toolbar"><button id="pitch-save">현재 분석 저장</button><button id="pitch-import">선택한 결과 가져오기</button><button id="pitch-csv">선수 CSV 내보내기</button></div></div><div id="pitch-list" class="library-list library-card"></div><div id="pitch-paging" class="toolbar"></div>';
library.batch.innerHTML='<h2>다중 영상 분석</h2><div class="panel"><p>MP4를 선택하면 이 컴퓨터에서 한 영상씩 분석합니다.</p><div id="batch-fields" class="library-form"></div><div class="toolbar"><button id="batch-run">대기열 실행</button><button id="batch-save">완료 영상 저장</button><button id="batch-single">개별 영상 분석</button></div><p id="batch-progress" aria-live="polite"></p><div id="batch-list" class="library-list"></div></div>';
library.growth.innerHTML='<h2>성장 분석</h2><div id="growth-fields" class="library-form"></div><div id="growth-content"></div><form id="goal-form" class="panel library-card"><h3>개인 목표</h3><div id="goal-fields" class="library-form"></div><button>현재 측정 조건으로 목표 생성</button></form><div id="goal-list" class="library-list"></div>';
const management=el('div',undefined,'panel library-card');
management.innerHTML='<h3>로컬 데이터 관리</h3><div id="backup-fields" class="library-form"></div><div class="toolbar"><button id="library-backup">SQLite 백업</button><button id="library-restore">백업 복원</button><button id="library-export">전체 데이터 JSON</button></div>';
$('settings').append(management);

function libraryField(parent,id,label,type='text',choices=[]){
    const l=el('label',label), input=el(type==='select'?'select':'input');
    input.id=id;
    if(type==='select')for(const [value,title] of choices)libOption(input,value,title);
    else input.type=type;
    l.append(input);$(parent).append(l);return input;
}
function libOption(select,value,label){const x=el('option',label);x.value=value;select.append(x);}
function libButton(label,action){const b=el('button',label);b.type='button';b.onclick=()=>libAction(action);return b;}
function libRow(parent,label,buttons=[]){
    const row=el('div',undefined,'panel toolbar');row.append(el('span',label),...buttons);$(parent).append(row);return row;
}
const libraryToday=()=>localDate(new Date());
function localDate(d){return [d.getFullYear(),String(d.getMonth()+1).padStart(2,'0'),String(d.getDate()).padStart(2,'0')].join('-');}
const handChoices=[['','미지정'],['Right','우완'],['Left','좌완']];
const pitchTypes=['미분류','포심','투심','싱커','커터','슬라이더','커브','체인지업','스플리터','포크','기타'].map(x=>[x,x]);
const athlete=['train-player','growth-player','batch-player'];
for(const [id,label,type] of [['name','선수 이름','text'],['team','소속팀','text'],['age','나이','number'],['heightCm','신장 (cm)','number'],
    ['weightKg','체중 (kg)','number'],['pitchStyle','투구 유형','text'],['notes','선수 메모','text']]){
    const field=libraryField('player-fields','player-'+id,label,type);
    if(type==='number')field.step=id==='age'?'1':'0.1';
}
$('player-name').required=true;
libraryField('player-fields','player-hand','투구 손','select',handChoices);
libraryField('player-fields','player-photo','프로필 사진','file').accept='image/png,image/jpeg,image/webp';
libraryField('player-fields','player-remove-photo','기존 사진 제거','checkbox');
libraryField('player-fields','player-synthetic','가상 선수','checkbox');
libraryField('training-select','train-player','선수','select');
libraryField('training-select','train-session','훈련 세션','select');
libraryField('session-fields','session-title','훈련 세션 이름').required=true;
libraryField('session-fields','session-date','훈련 날짜','date').value=libraryToday();
libraryField('session-fields','session-notes','세션 메모');
libraryField('pitch-fields','pitch-date','촬영 날짜','date').value=libraryToday();
libraryField('pitch-fields','pitch-slot','저장 슬롯','select',[['A','A 영상'],['B','B 영상']]);
libraryField('pitch-fields','pitch-type','구종','select',pitchTypes);
libraryField('pitch-fields','pitch-notes','투구 메모');
libraryField('pitch-fields','pitch-path','원본 영상의 로컬 절대 경로');
libraryField('pitch-fields','pitch-synthetic','가상 투구','checkbox');
libraryField('pitch-fields','pitch-import-file','기존 분석 JSON 또는 CSV','file').accept='.json,.csv';
libraryField('batch-fields','batch-files','MP4 영상 여러 개','file').accept='.mp4';
$('batch-files').multiple=true;
libraryField('batch-fields','batch-player','저장할 선수','select');
libraryField('batch-fields','batch-session','훈련 세션','select');
libraryField('batch-fields','batch-date','촬영 날짜','date').value=libraryToday();
libraryField('batch-fields','batch-type','구종','select',pitchTypes);
libraryField('batch-fields','batch-hand','투구 손','select',handChoices);
libraryField('batch-fields','batch-synthetic','가상 영상','checkbox');
libraryField('growth-fields','growth-player','선수','select');
libraryField('growth-fields','growth-session','훈련 세션','select');
libraryField('growth-fields','growth-range','기간','select',[['7','최근 7일'],['30','최근 30일'],['90','최근 90일'],['all','전체'],['custom','사용자 지정']]).value='all';
libraryField('growth-fields','growth-from','시작','date');
libraryField('growth-fields','growth-to','종료','date');
libraryField('growth-fields','growth-metric','지표','select',[['AverageSpeedKmh','평균 구속']]);
libraryField('growth-fields','growth-group','호환 측정 조건','select');
libraryField('goal-fields','goal-title','목표 이름').required=true;
libraryField('goal-fields','goal-operation','목표 방식','select',[['IncreaseMean','평균 증가'],['ReduceDeviation','표준편차 감소']]);
libraryField('goal-fields','goal-change','변화 목표량','number').step='any';
libraryField('goal-fields','goal-start','시작일','date').value=libraryToday();
libraryField('goal-fields','goal-end','종료일','date').value=libraryToday();
libraryField('backup-fields','library-backup-file','복원할 SQLite 파일','file').accept='.sqlite,.sqlite3,.db';

let selectedPlayer='',playerPage=1,pitchPage=1,sessionPage=1,editingPlayer=null,latestStats=null;
const libraryRequests={};
function libValue(id){return $(id).value.trim();}
function libNumber(id){return libValue(id)===''?null:Number(libValue(id));}
async function libFetch(path,{method='GET',body,signal}={}){
    const isJson=body!==undefined&&!(body instanceof Blob)&&!(body instanceof FormData);
    const r=await fetch('/api/library'+path,{method,signal,body:isJson?JSON.stringify(body):body,
        headers:isJson?{'Content-Type':'application/json'}:{}});
    if(!r.ok)throw Error(await r.text());
    return r;
}
async function libJson(path,method='GET',body){return (await libFetch(path,{method,body})).json();}
async function libAction(action){
    if(!online){message('선수 데이터는 로컬 대시보드에서 관리할 수 있습니다.');return;}
    try{await action();}catch(error){message(error.message);}
}
async function libDownload(path,name){
    const response=await libFetch(path);
    const url=URL.createObjectURL(await response.blob());
    const a=el('a');a.href=url;a.download=name;a.click();setTimeout(()=>URL.revokeObjectURL(url),1000);
}
function selected(){if(!selectedPlayer)throw Error('선수를 선택하세요.');return Number(selectedPlayer);}
function resetSelect(id,rows,previous,placeholder){
    const s=$(id);s.replaceChildren();libOption(s,'',placeholder);
    for(const [value,label] of rows)libOption(s,value,label);
    if([...s.options].some(o=>o.value===String(previous)))s.value=String(previous);
}
async function lookupPlayers(){
    const rows=[];
    for(let i=1;;i++){
        const r=await libJson('/players?size=100&details=false&page='+i);
        rows.push(...r.items.map(p=>[p.id,p.name+(p.synthetic?' · 가상':'')]));
        if(rows.length>=r.total)break;
    }
    if(selectedPlayer&&!rows.some(([id])=>String(id)===selectedPlayer))selectedPlayer='';
    for(const id of athlete)resetSelect(id,rows,selectedPlayer,'선수 선택');
}
async function lookupSessions(){
    const rows=[];
    if(selectedPlayer){
        for(let i=1;;i++){
            const r=await libJson('/players/'+selectedPlayer+'/sessions?size=100&page='+i);
            rows.push(...r.items.map(s=>[s.id,s.date+' · '+s.title]));
            if(rows.length>=r.total)break;
        }
    }
    for(const id of ['train-session','batch-session','growth-session'])resetSelect(id,rows,$(id).value,'세션 전체 / 미지정');
}
for(const id of athlete)$(id).onchange=()=>libAction(async()=>{
    selectedPlayer=$(id).value;
    for(const other of athlete)$(other).value=selectedPlayer;
    for(const field of ['train-session','batch-session','growth-session'])$(field).value='';
    pitchPage=sessionPage=1;
    await lookupSessions();await loadLibrary(tab);
});
function pageButtons(target,current,total,size,handler){
    const pane=$(target);pane.replaceChildren(el('span',current+' / '+Math.max(1,Math.ceil(total/size))+' 페이지 · '+total+'건'));
    if(current>1)pane.append(libButton('이전',()=>handler(current-1)));
    if(current*size<total)pane.append(libButton('다음',()=>handler(current+1)));
}
function editPlayer(p){
    editingPlayer=p;
    for(const k of ['name','team','age','heightCm','weightKg','hand','pitchStyle','notes'])$('player-'+k).value=p?.[k]??'';
    $('player-photo').value='';$('player-remove-photo').checked=false;$('player-synthetic').checked=Boolean(p?.synthetic);
}
$('player-reset').onclick=()=>editPlayer(null);
$('player-form').onsubmit=e=>{
    e.preventDefault();libAction(async()=>{
        const file=$('player-photo').files[0];
        if(file&&file.size>1024*1024)throw Error('사진은 1 MiB 이하로 선택하세요.');
        let photo=$('player-remove-photo').checked?null:editingPlayer?.photo??null;
        if(file)photo=await new Promise((resolve,reject)=>{const fr=new FileReader();fr.onload=()=>resolve(fr.result);fr.onerror=reject;fr.readAsDataURL(file);});
        const payload={photo,synthetic:$('player-synthetic').checked};
        for(const k of ['name','team','hand','pitchStyle','notes'])payload[k]=libValue('player-'+k);
        for(const k of ['age','heightCm','weightKg'])payload[k]=libNumber('player-'+k);
        const r=await libJson('/players'+(editingPlayer?'/'+editingPlayer.id:''),editingPlayer?'PUT':'POST',payload);
        selectedPlayer=String(r.id);editPlayer(null);await lookupPlayers();await lookupSessions();await showPlayers();message('선수 저장 완료');
    });
};
async function showPlayers(){
    const r=await libJson('/players?page='+playerPage);
    $('player-list').replaceChildren();
    for(const p of r.items){
        const row=libRow('player-list',p.name+(p.team?' · '+p.team:'')+(p.synthetic?' · 가상 선수':''),[
            libButton('프로필 수정',()=>editPlayer(p)),
            libButton('훈련 기록',async()=>{selectedPlayer=String(p.id);navigate('training');}),
            libButton('선수 삭제',async()=>{
                if(!confirm(p.name+' 선수와 연결된 세션·투구·목표를 삭제할까요?'))return;
                await libJson('/players/'+p.id,'DELETE');editPlayer(null);await lookupPlayers();await showPlayers();
            })]);
        if(typeof p.photo==='string'&&/^data:image\/(png|jpeg|webp);base64,/.test(p.photo)){
            const photo=el('img');photo.src=p.photo;photo.alt='선수 프로필';photo.width=48;photo.height=48;
            photo.style.objectFit='cover';row.prepend(photo);
        }
    }
    if(!r.items.length)$('player-list').append(el('p','등록 선수가 없습니다.'));
    pageButtons('player-paging',r.page,r.total,r.size,async n=>{playerPage=n;await showPlayers();});
}
async function showOverview(){
    const d=await libJson('/overview'), panel=$('club-summary');
    panel.replaceChildren();
    for(const [title,value] of [['등록 선수',d.players],['저장 투구',d.pitches]]){
        const box=el('article',undefined,'card');box.append(el('h3',title),el('p',String(value),'number'));panel.append(box);
    }
    for(const [title,items] of [['최근 훈련',d.recent.map(s=>s.date+' · '+s.name+' · '+s.title+(s.synthetic?' · 가상':''))],
        ['측정 조건별 개인 최고 기록',d.records.map(r=>r.name+' · '+number(r.value)+' '+r.unit+' · '+r.samples+'개'+(r.source==='Synthetic'?' · 가상':''))]]){
        const box=el('article',undefined,'panel');box.append(el('h3',title));
        for(const item of items)box.append(el('p',item));
        if(!items.length)box.append(el('p','기록이 없습니다.'));
        panel.append(box);
    }
}
$('session-form').onsubmit=e=>{e.preventDefault();libAction(async()=>{
    const session=await libJson('/sessions','POST',{pitcherId:selected(),date:libValue('session-date'),title:libValue('session-title'),notes:libValue('session-notes')});
    await lookupSessions();$('train-session').value=String(session.id);await showTraining();
});};
function pitchInput(prefix){
    return {pitcherId:selected(),sessionId:libNumber(prefix==='batch'?'batch-session':'train-session'),date:libValue(prefix+'-date'),
        pitchType:libValue(prefix+'-type'),synthetic:$(prefix+'-synthetic').checked};
}
function currentSave(){
    return {...pitchInput('pitch'),slot:libValue('pitch-slot'),notes:libValue('pitch-notes'),videoPath:libValue('pitch-path'),
        analysisId:data.analysisId};
}
$('pitch-save').onclick=()=>libAction(async()=>{
    const r=await libJson('/pitches','POST',[currentSave()]);
    message(r[0].inserted?'투구 저장 완료':'같은 영상 또는 분석이 이미 저장되어 있습니다.');await showTraining();
});
$('pitch-import').onclick=()=>libAction(async()=>{
    const file=$('pitch-import-file').files[0];
    if(!file)throw Error('분석 JSON 또는 CSV를 선택하세요.');
    const r=await libJson('/import/'+(file.name.toLowerCase().endsWith('.csv')?'csv':'json'),'POST',
        {pitch:currentSave(),content:await file.text()});
    message(r[0].inserted?'결과 가져오기 완료':'같은 분석이 이미 저장되어 있습니다.');await showTraining();
});
$('pitch-csv').onclick=()=>libAction(()=>libDownload('/players/'+selected()+'/csv','pitcher-records.csv'));
$('train-session').onchange=()=>libAction(async()=>{pitchPage=1;await showTraining();});
async function showTraining(){
    $('session-list').replaceChildren();$('session-paging').replaceChildren();$('pitch-list').replaceChildren();$('pitch-paging').replaceChildren();
    if(!selectedPlayer){$('pitch-list').append(el('p','선수를 선택하세요.'));return;}
    const r=await libJson('/players/'+selectedPlayer+'/sessions?page='+sessionPage+'&size=8');
    for(const s of r.items)libRow('session-list',s.date+' · '+s.title,[
        libButton('세션 투구 조회',async()=>{$('train-session').value=String(s.id);pitchPage=1;await showTraining();}),
        libButton('세션 삭제',async()=>{
            if(!confirm('이 세션과 연결된 투구를 삭제할까요?'))return;
            await libJson('/sessions/'+s.id,'DELETE');await lookupSessions();await showTraining();
        })]);
    pageButtons('session-paging',r.page,r.total,r.size,async n=>{sessionPage=n;await showTraining();});
    const query=new URLSearchParams({page:pitchPage,size:25});
    if(libValue('train-session'))query.set('session',libValue('train-session'));
    const p=await libJson('/players/'+selectedPlayer+'/pitches?'+query);
    for(const item of p.items)libRow('pitch-list',item.date+' · '+item.pitchType+' · '+(item.fileName||'분석 결과')+(item.source==='Synthetic'?' · 가상':''),[
        libButton('투구 열기',()=>openPitch(item.id)),
        libButton('투구 삭제',async()=>{if(confirm('이 투구 기록을 삭제할까요?')){await libJson('/pitches/'+item.id,'DELETE');await showTraining();}})
    ]);
    pageButtons('pitch-paging',p.page,p.total,p.size,async n=>{pitchPage=n;await showTraining();});
}
const savedViewer=el('div',undefined,'panel library-card hidden');
savedViewer.id='saved-pitch-viewer';$('compare-timeline').before(savedViewer);
let savedAnalysisId=null, csvVideoUrl=null;
async function openPitch(id){
    const {record:r,measurements}=await libJson('/pitches/'+id);
    if(csvVideoUrl){URL.revokeObjectURL(csvVideoUrl);csvVideoUrl=null;}
    savedViewer.replaceChildren(el('h3',r.date+' · '+r.pitchType+(r.source==='Synthetic'?' · 가상':'')),el('p',r.notes??''));
    savedViewer.classList.remove('hidden');
    const path=el('input');path.value=r.filePath??'';path.placeholder='원본 영상의 로컬 절대 경로';path.setAttribute('aria-label','영상 다시 연결');
    const bar=el('div',undefined,'toolbar');bar.append(path,libButton('영상 재연결',async()=>{
        await libFetch('/pitches/'+id+'/video',{method:'PUT',body:{path:path.value}});await openPitch(id);
    }));
    const local=el('input');local.type='file';local.accept='video/*';
    local.setAttribute('aria-label','이 창에서만 원본 영상 열기');
    const slot=r.slot.toLowerCase(),video=r.snapshot?$(slot==='a'?'va':'vb'):el('video');
    local.onchange=()=>{
        if(!local.files.length)return;
        if(!r.snapshot){
            if(csvVideoUrl)URL.revokeObjectURL(csvVideoUrl);
            csvVideoUrl=URL.createObjectURL(local.files[0]);video.src=csvVideoUrl;return;
        }
        clearVideo(slot);urls[slot]=URL.createObjectURL(local.files[0]);video.src=urls[slot];$('empty-'+slot).classList.add('hidden');
    };
    bar.append(local);savedViewer.append(bar);
    if(r.snapshot){
        detachVideos();$('compare-timeline').before(savedViewer);
        data=JSON.parse(r.snapshot);savedAnalysisId=data.analysisId;render();
        if(r.filePath){
            video.src='/api/library/pitches/'+id+'/video';$('empty-'+slot).classList.add('hidden');
            video.addEventListener('error',()=>message('연결된 영상 파일을 재생할 수 없습니다. 원본 파일을 다시 연결하세요.'),{once:true});
        }
        navigate('compare');
    }else{
        library.training.append(savedViewer);
        savedAnalysisId=null;
        video.controls=true;video.style.width='100%';video.style.maxHeight='360px';
        if(r.filePath)video.src='/api/library/pitches/'+id+'/video';
        savedViewer.append(video,el('p','가져온 CSV 측정값'));
        for(const m of measurements)savedViewer.append(el('p',m.metric+' · '+number(m.value)+' '+m.unit+' · '+m.status));
        if(tab!=='training')navigate('training');
    }
    savedViewer.scrollIntoView({block:'start'});
}

const queue=[];
let runningQueue=false;
function queueView(){
    const completed=queue.filter(q=>q.state==='완료'||q.state==='저장됨').length;
    $('batch-progress').textContent=completed+' / '+queue.length+' 완료';
    $('batch-list').replaceChildren();
    for(const q of queue){
        const buttons=[];
        if(q.state==='대기'||q.state==='분석 중')buttons.push(libButton('취소',()=>{q.state='취소';q.controller?.abort();queueView();}));
        if(q.state==='실패'||q.state==='취소')buttons.push(libButton('재시도',()=>{q.state='대기';q.error='';queueView();return runQueue();}));
        if(q.key)buttons.push(libButton('분석 결과',async()=>{
            savedViewer.classList.add('hidden');detachVideos();data=await libJson('/batch/'+q.key);render();
            const v=$('va');urls.a=URL.createObjectURL(q.file);v.src=urls.a;$('empty-a').classList.add('hidden');navigate('compare');
        }));
        libRow('batch-list',q.file.name+' · '+q.state+(q.cached?' · 캐시':'')+(q.error?' · '+q.error:''),buttons);
    }
}
$('batch-files').onchange=()=>{
    for(const file of $('batch-files').files)queue.push({file,state:'대기'});
    $('batch-files').value='';queueView();
};
async function runQueue(){
    if(runningQueue)return;
    runningQueue=true;
    try{
        let q;
        while((q=queue.find(q=>q.state==='대기'))){
            q.state='분석 중';q.controller=new AbortController();queueView();
            try{
                const form=new FormData();form.append('video',q.file);
                const r=await(await libFetch('/batch?hand='+encodeURIComponent(libValue('batch-hand')),{method:'POST',body:form,signal:q.controller.signal})).json();
                if(q.state!=='취소'){q.key=r.key;q.cached=r.cached;q.state='완료';}
            }catch(error){
                if(q.state!=='취소'){q.state='실패';q.error=error.message;}
            }finally{q.controller=null;queueView();}
        }
    }finally{runningQueue=false;}
}
$('batch-run').onclick=()=>libAction(runQueue);
$('batch-single').onclick=()=>navigate('upload');
$('batch-save').onclick=()=>libAction(async()=>{
    const rows=queue.filter(q=>q.state==='완료');
    if(!rows.length)throw Error('저장할 완료 영상이 없습니다.');
    const pitch=pitchInput('batch');
    const saved=await libJson('/pitches','POST',rows.map(q=>({...pitch,cacheKey:q.key})));
    rows.forEach((q,i)=>{q.state='저장됨';q.cached=q.cached||!saved[i].inserted;});
    queueView();message(saved.filter(r=>r.inserted).length+'개 저장 · 중복 '+saved.filter(r=>!r.inserted).length+'개');
});

const metricNames={AverageSpeedKmh:'평균 구속',InitialSpeedKmh:'초기 구속',TotalTime:'투구 시간',RelativeStride:'상대 보폭',
    MaxKneeHeight:'최대 무릎 높이',EstimatedReleaseHeight:'릴리스 높이',EstimatedReleaseElbowAngle:'릴리스 팔꿈치 각도',
    EstimatedReleaseTorsoTilt:'몸통 기울기',ReleaseShoulderLineAngle:'어깨선 각도',FootPlantKneeAngle:'착지 무릎 각도',
    PeakLegLiftToFootPlant:'레그 리프트부터 착지',FootPlantToEstimatedRelease:'착지부터 릴리스',ReleaseImageX:'릴리스 X',ReleaseImageY:'릴리스 Y'};
function statText(x,unit){
    if(!x)return '유효 측정값 없음';
    return x.count+'개 · 평균 '+number(x.mean)+' · 최저 '+number(x.min)+' · 최고 '+number(x.max)+' · 중앙값 '+number(x.median)+
        ' · Q1 '+number(x.q1)+' · Q3 '+number(x.q3)+' · 표준편차 '+number(x.standardDeviation)+' '+unit+
        (x.consistencyReady?'':' · 일관성 해석에는 3개 이상 필요');
}
function plotLibrary(parent,title,points,scatter=false){
    const panel=el('article',undefined,'panel library-card library-chart');panel.append(el('h3',title));parent.append(panel);
    if(!points.length){panel.append(el('p','표시할 점이 없습니다.'));return;}
    const x=p=>scatter?p.x:Date.parse(p.date+'T00:00:00Z'),y=p=>scatter?p.y:p.value;
    const xs=points.map(x),ys=points.map(y),xmin=Math.min(...xs),ymin=Math.min(...ys);
    const dx=Math.max(Math.max(...xs)-xmin,scatter?.001:86400000),dy=Math.max(Math.max(...ys)-ymin,.001);
    const root=svg('svg',{viewBox:'0 0 640 210',role:'img','aria-label':title});
    for(let i=0;i<5;i++){
        const pos=175-i*34;
        root.append(svg('line',{x1:70,y1:pos,x2:620,y2:pos,stroke:'#243249'}),
            svg('text',{x:65,y:pos+3,fill:'#94a5bd','font-size':10,'text-anchor':'end'},number(ymin+dy*i/4)));
    }
    const xy=p=>[70+540*(x(p)-xmin)/dx,175-136*(y(p)-ymin)/dy];
    if(!scatter)root.append(svg('polyline',{points:points.map(p=>xy(p).join(',')).join(' '),fill:'none',stroke:'#48ddc2','stroke-width':1.5}));
    for(const p of points){
        const [cx,cy]=xy(p),dot=svg('circle',{cx,cy,r:4,fill:'#48ddc2',tabindex:p.id?'0':'-1'});
        dot.append(svg('title',{},p.date+' · '+number(y(p))+(p.deviation==null?'':' · 평균 대비 '+number(p.deviation))));
        if(p.id){
            dot.onclick=()=>libAction(()=>openPitch(p.id));
            dot.onkeydown=e=>{if(e.key==='Enter'||e.key===' '){e.preventDefault();dot.onclick();}};
        }
        root.append(dot);
    }
    root.append(svg('text',{x:70,y:199,fill:'#94a5bd','font-size':10},scatter?'영상 정규화 X':points[0].date),
        svg('text',{x:620,y:199,fill:'#94a5bd','font-size':10,'text-anchor':'end'},scatter?'오른쪽 방향':points.at(-1).date));
    panel.append(root);
}
async function showGrowth(){
    $('growth-content').replaceChildren();$('goal-list').replaceChildren();latestStats=null;
    if(!selectedPlayer){$('growth-content').append(el('p','선수를 선택하세요.'));return;}
    const metric=$('growth-metric').value||'AverageSpeedKmh',query=new URLSearchParams({metric});
    const period=libValue('growth-range');
    if(period==='custom'){
        if(libValue('growth-from'))query.set('from',libValue('growth-from'));
        if(libValue('growth-to'))query.set('to',libValue('growth-to'));
    }else if(period!=='all'){
        const start=new Date();start.setDate(start.getDate()-Number(period)+1);
        query.set('from',localDate(start));query.set('to',libraryToday());
    }
    if(libValue('growth-session'))query.set('session',libValue('growth-session'));
    latestStats=await libJson('/players/'+selectedPlayer+'/stats?'+query);
    resetSelect('growth-metric',latestStats.availableMetrics.map(x=>[x,metricNames[x]??x]),metric,'지표 선택');
    if(!$('growth-metric').value)$('growth-metric').value='AverageSpeedKmh';
    const previous=$('growth-group').value;
    resetSelect('growth-group',latestStats.groups.map((g,i)=>[i,'조건 '+(i+1)+' · '+g.summary.count+'개']),previous,'호환 기록 없음');
    if(!$('growth-group').value&&latestStats.groups.length)$('growth-group').value='0';
    renderGrowth();
    const goals=await libJson('/players/'+selectedPlayer+'/goals');
    for(const g of goals){
        const title=g.goal.title+' · '+g.goal.start+' ~ '+g.goal.end+' · 기준 '+number(g.baseline)+' · 현재 '+number(g.current)+' '+(g.unit??'')+
            ' · '+(g.progress===null?'비교 가능한 표본 부족':number(g.progress*100)+'%');
        libRow('goal-list',title,[libButton('목표 삭제',async()=>{if(confirm('이 목표를 삭제할까요?')){await libJson('/goals/'+g.goal.id,'DELETE');await showGrowth();}})]);
    }
}
function renderGrowth(){
    if(!latestStats)return;
    const panel=$('growth-content');panel.replaceChildren(el('p','전체 '+latestStats.total+' · 결측 또는 조건 미확인 '+latestStats.excluded+' · 호환 조건 '+latestStats.groups.length));
    const g=$('growth-group').value===''?null:latestStats.groups[Number($('growth-group').value)];
    if(g){
        const box=el('div',undefined,'panel');
        let conditions=g.key;try{conditions=JSON.parse(g.key).join(' · ');}catch{}
        box.append(el('p',conditions,'muted'),el('p',statText(g.summary,g.unit)),el('p','최근 30일 '+statText(g.recent,g.unit)),
            el('p','그 이전 '+statText(g.past,g.unit)));
        for(const s of g.sessions)box.append(el('p',(s.session??'미지정 세션')+' · '+statText(s.summary,g.unit)));
        panel.append(box);
        plotLibrary(panel,metricNames[latestStats.metric]??latestStats.metric,g.points);
        plotLibrary(panel,'일자별 표본 표준편차 · 3개 이상',g.consistency.map(d=>({date:d.date,value:d.summary.standardDeviation})));
    }
    for(const [i,d] of latestStats.release.entries()){
        plotLibrary(panel,'릴리스 위치 분포 · 조건 '+(i+1),d.points,true);
        panel.append(el('p','X '+statText(d.x,'norm')+' / Y '+statText(d.y,'norm')));
    }
    if(latestStats.exclusions.length){
        const list=el('details',undefined,'panel library-card');list.append(el('summary','제외된 투구와 사유'));
        for(const e of latestStats.exclusions)list.append(el('p',e.count+'개 · '+e.reason));
        for(const r of latestStats.excludedRecords)list.append(libButton(r.date+' · '+(r.value==null?'측정 불가':number(r.value)+' '+r.unit),()=>openPitch(r.id)));
        panel.append(list);
    }
}
for(const f of ['growth-session','growth-range','growth-from','growth-to','growth-metric'])$(f).onchange=()=>libAction(showGrowth);
$('growth-group').onchange=renderGrowth;
$('goal-form').onsubmit=e=>{e.preventDefault();libAction(async()=>{
    const index=$('growth-group').value;
    if(index===''||!latestStats?.groups[index])throw Error('호환 측정 조건을 선택하세요.');
    await libJson('/goals','POST',{pitcherId:selected(),title:libValue('goal-title'),metric:latestStats.metric,
        comparisonKey:latestStats.groups[index].key,operation:libValue('goal-operation'),change:libNumber('goal-change'),
        start:libValue('goal-start'),end:libValue('goal-end')});
    await showGrowth();
});};
$('library-backup').onclick=()=>libAction(()=>libDownload('/backup','pitchanalyzer.sqlite'));
$('library-export').onclick=()=>libAction(()=>libDownload('/export','pitchanalyzer-local-data.json'));
$('library-restore').onclick=()=>libAction(async()=>{
    const f=$('library-backup-file').files[0];if(!f)throw Error('복원할 SQLite 파일을 선택하세요.');
    if(!confirm('현재 로컬 선수·훈련 기록을 선택한 백업으로 교체할까요?'))return;
    await libFetch('/restore?confirm=replace',{method:'POST',body:f});
    selectedPlayer='';editPlayer(null);message('SQLite 백업 복원 완료');
});
async function loadLibrary(id){
    const stamp=Symbol(id);libraryRequests[id]=stamp;
    if(id==='club')return showOverview();
    if(id==='players')return showPlayers();
    if(['training','growth','batch'].includes(id)){
        await lookupPlayers();await lookupSessions();
        if(libraryRequests[id]!==stamp)return;
    }
    if(id==='training')return showTraining();
    if(id==='growth')return showGrowth();
    if(id==='batch')queueView();
}
const navigateStageTen=navigate;
navigate=function(id){
    navigateStageTen(id);
    if(library[id])libAction(()=>loadLibrary(id));
};
const renderLibraryBase=render;
render=function(){
    if(savedAnalysisId&&savedAnalysisId!==data.analysisId)savedViewer.classList.add('hidden');
    renderLibraryBase();
};
if(online)tab='club';
