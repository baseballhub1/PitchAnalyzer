const coachingSection=el('section',undefined,'hidden');
coachingSection.id='coaching';
$('report').after(coachingSection);
names.coaching='코칭 리포트';
for(const [page,label] of Object.entries({home:'종합 분석',joints:'투구 자세',ball:'구속 및 공 궤적',compare:'A/B 비교'})){
    names[page]=label;
    $('nav').querySelector('[data-page="'+page+'"]').textContent=label;
}
const coachNav=el('button',names.coaching);
coachNav.dataset.page='coaching';
coachNav.onclick=()=>navigate('coaching');
$('nav').append(coachNav);

const options=el('div',undefined,'toolbar');
$('analyze').parentNode.after(options);
function coachCheck(parent,label,id){
    const wrapper=el('label'), input=el('input');
    input.type='checkbox';input.id=id;
    wrapper.append(input,document.createTextNode(' '+label));parent.append(wrapper);
    return input;
}
const targetB=coachCheck(options,'B를 개인 참고 자세로 지정','target-b');
const samePitcher=coachCheck(options,'같은 투수의 두 투구','same-pitcher');
for(const input of [targetB,samePitcher]) input.onchange=()=>{if(analysisReady)runAnalysis(false);};

const visualPanel=el('div',undefined,'panel full');
visualPanel.id='coaching-visual';
$('compare-timeline').before(visualPanel);
visualPanel.append(el('h3','진행률 기준 스켈레톤 비교'));
const overlayTools=el('div',undefined,'toolbar');
const overlayStatus=el('p',undefined,'notice'), angles=el('p',undefined,'muted');
const compareCanvas=el('canvas');
compareCanvas.width=900;compareCanvas.height=470;
compareCanvas.style.cssText='width:100%;height:auto;background:#060b12;border-radius:8px';
compareCanvas.setAttribute('aria-label','A/B 스켈레톤과 릴리스 손목 위치');
const mirrorB=coachCheck(overlayTools,'다른 투구 손의 B 좌우 반전','mirror-coaching');
mirrorB.checked=true;
const showVideo=coachCheck(overlayTools,'원본 영상 확인 · 반투명 중첩','video-coaching');
const pathLabel=el('label','강조 관절 '), pathJoint=el('select');
pathJoint.id='coaching-joint';
for(const [id,label] of [['throwWrist','투구측 손목'],['throwElbow','투구측 팔꿈치'],['frontKnee','앞무릎'],
    ['shoulder','어깨'],['hip','골반'],['nose','머리'],['ankle','발목']]){
    const o=el('option',label);o.value=id;pathJoint.append(o);
}
pathLabel.append(pathJoint);overlayTools.append(pathLabel);
visualPanel.append(overlayTools,overlayStatus,compareCanvas,angles);
visualPanel.append(el('small','A 청록 · B 주황 · 점선은 보간 · 네모는 수동 지정 · 점선 원은 릴리스 손목 추정 위치'));
const painter=compareCanvas.getContext('2d');
const edges=[[0,11],[0,12],[11,12],[11,13],[13,15],[12,14],[14,16],[11,23],[12,24],[23,24],[23,25],[25,27],[24,26],[26,28]];
let fixedFrames=null, lastVisualKey='', lastReportId;
function highlightedJoints(slot,code){
    const left=slot.hand==='Left';
    return ({throwWrist:[left?15:16],throwElbow:[left?13:14],frontKnee:[left?26:25],shoulder:[11,12],hip:[23,24],nose:[0],ankle:[27,28]})[code]??[];
}
function closestTime(frames,t){
    let low=0,high=frames.length-1;
    if(high<0||!Number.isFinite(t))return null;
    while(low<high){const mid=(low+high)>>1;if(frames[mid].playbackTime<t)low=mid+1;else high=mid;}
    const frame=low>0&&Math.abs(frames[low-1].playbackTime-t)<Math.abs(frames[low].playbackTime-t)?frames[low-1]:frames[low];
    return Math.abs(frame.playbackTime-t)<=.075?frame:null;
}
function selectedFrames(report){
    const sync=plan()?.samples[Number($('scrub').value)];
    return ['a','b'].map(slot=>{
        const video=$(slot==='a'?'va':'vb'), entries=report[slot].frames;
        const f=fixedFrames?.[slot];
        if(f!=null)return entries.find(p=>p.frame===f)??null;
        const playback=video.src?video.currentTime:slot==='a'?sync?.timeA:sync?.timeB;
        return closestTime(entries,playback)??(!video.src&&!sync?entries[0]??null:null);
    });
}
function jumpTo(fa,fb,highlight){
    navigate('compare');stopPair();
    fixedFrames={a:fa,b:fb};
    if(highlight)pathJoint.value=highlight;
    lastVisualKey='';
    for(const [slot,frame] of [['a',fa],['b',fb]]){
        if(frame==null)continue;
        const stamp=data[slot].frames.find(f=>f.frame===frame), video=$(slot==='a'?'va':'vb');
        if(stamp&&video.src)video.currentTime=stamp.playbackTime;
    }
    visualPanel.scrollIntoView({block:'start'});
}
for(const id of ['scrub','sync','play-both','prev-a','next-a','prev-b','next-b','individual-a','individual-b','video-a','video-b']){
    const control=$(id);
    control.addEventListener(control.tagName==='BUTTON'?'click':'input',()=>{fixedFrames=null;lastVisualKey='';});
}
for(const id of ['va','vb']){
    $(id).addEventListener('play',()=>{fixedFrames=null;lastVisualKey='';});
    $(id).addEventListener('seeking',()=>{lastVisualKey='';});
    $(id).addEventListener('loadeddata',()=>{lastVisualKey='';});
}
function visualTick(){
    requestAnimationFrame(visualTick);
    if(tab!=='compare'||!data.coaching||!painter)return;
    const r=data.coaching,[a,b]=selectedFrames(r);
    const key=[data.analysisId,a?.frame,b?.frame,mirrorB.checked,showVideo.checked,pathJoint.value].join('|');
    if(key===lastVisualKey)return;
    lastVisualKey=key;
    const format=(frame,side)=>frame?side+' '+frame.frame+'번 · 팔꿈치 '+degrees(frame.elbow)+' · 앞무릎 '+degrees(frame.frontKnee)+
        ' · 어깨 '+degrees(frame.shoulder)+' · 몸통 '+degrees(frame.torso):side+' · 유효한 자세 프레임 없음';
    const degrees=v=>v==null?'—':number(v)+'°';
    angles.textContent=format(a,'A')+'  |  '+format(b,'B');
    overlayStatus.textContent=r.overlayReason;
    compareCanvas.hidden=!r.overlayAllowed;
    showVideo.disabled=!r.videoOverlayAllowed;
    mirrorB.disabled=!r.overlayAllowed||r.a.hand===r.b.hand;
    if(!r.overlayAllowed)return;
    const va=$('va'),vb=$('vb');
    const rotated=mirrorB.checked&&r.a.hand!==r.b.hand;
    const ready=(video,slot,frame)=>frame&&video.readyState>=2&&video.videoWidth===data[slot].width&&
        video.videoHeight===data[slot].height&&Math.abs(video.currentTime-frame.playbackTime)<.075;
    const videoReady=showVideo.checked&&r.videoOverlayAllowed&&ready(va,'a',a)&&ready(vb,'b',b);
    if(showVideo.checked&&!videoReady)overlayStatus.textContent+=' 반투명 영상에는 두 원본 영상의 해상도·재생 프레임 일치가 필요합니다.';
    painter.clearRect(0,0,compareCanvas.width,compareCanvas.height);
    if(videoReady){drawImage(r.a,va,false);drawImage(r.b,vb,rotated);}
    drawSkeleton(r.a,a,false,'#48ddc2');drawSkeleton(r.b,b,rotated,'#ffb56b');
}
function transform(slot,flip){
    const zoom=118/slot.bodyScale,x=compareCanvas.width/2,y=compareCanvas.height*.60;
    return [x-(flip?-1:1)*slot.anchorX*zoom,y-slot.anchorY*zoom,(flip?-1:1)*zoom,zoom];
}
function drawImage(slot,video,flip){
    const [x,y,sx,sy]=transform(slot,flip);
    const uprightHeight=slot.rotation%180===0?video.videoHeight:video.videoWidth;
    const w=video.videoWidth/uprightHeight,h=video.videoHeight/uprightHeight;
    painter.save();
    painter.globalAlpha=.46;
    painter.translate(x,y);painter.scale(sx,sy);
    if(slot.sourceMirrored){painter.translate(slot.aspect,0);painter.scale(-1,1);}
    if(slot.rotation===90){painter.translate(h,0);painter.rotate(Math.PI/2);}
    if(slot.rotation===180){painter.translate(w,h);painter.rotate(Math.PI);}
    if(slot.rotation===270){painter.translate(0,w);painter.rotate(-Math.PI/2);}
    painter.drawImage(video,0,0,w,h);painter.restore();
}
function drawSkeleton(slot,frame,flip,color){
    if(!frame)return;
    const [x,y,sx,sy]=transform(slot,flip);
    const pixel=p=>[x+p.x*sx,y+p.y*sy];
    const selected=highlightedJoints(slot,pathJoint.value);
    const line=(one,two,width,dashed=false)=>{
        painter.strokeStyle=color;painter.lineWidth=width;painter.setLineDash(dashed?[5,5]:[]);
        painter.beginPath();painter.moveTo(...pixel(one));painter.lineTo(...pixel(two));painter.stroke();
    };
    const index=slot.frames.findIndex(f=>f.frame===frame.frame);
    painter.globalAlpha=.40;
    for(let i=Math.max(index-30,1);i<=index;i++){
        const earlier=slot.frames[i-1],later=slot.frames[i];
        if(frame.playbackTime-earlier.playbackTime>.45||later.frame-earlier.frame!==1||
            later.playbackTime-earlier.playbackTime>.12)continue;
        for(const joint of selected){
            const p=earlier.points.find(p=>p.joint===joint),q=later.points.find(p=>p.joint===joint);
            if(p&&q)line(p,q,1.5,p.state==='Interpolated'||q.state==='Interpolated');
        }
    }
    painter.globalAlpha=.90;
    const points=new Map(frame.points.map(p=>[p.joint,p]));
    for(const [i,j] of edges)if(points.has(i)&&points.has(j)){
        const a=points.get(i),b=points.get(j);
        line(a,b,selected.includes(i)||selected.includes(j)?4:2,[a,b].some(p=>p.state==='Interpolated'));
    }
    painter.fillStyle=color;
    for(const p of points.values()){
        if(p.state==='Manual'){
            const [x,y]=pixel(p);
            painter.fillRect(x-4,y-4,8,8);
            continue;
        }
        painter.beginPath();painter.arc(...pixel(p),selected.includes(p.joint)?6:3,0,Math.PI*2);painter.fill();
    }
    const release=slot.frames.find(f=>f.frame===slot.releaseFrame)?.points.find(p=>
        p.joint===highlightedJoints(slot,'throwWrist')[0]&&p.state!=='Interpolated'&&p.state!=='Manual');
    if(release){
        painter.setLineDash([3,3]);painter.strokeStyle=color;painter.lineWidth=2;
        painter.beginPath();painter.arc(...pixel(release),9,0,Math.PI*2);painter.stroke();
    }
    painter.globalAlpha=1;painter.setLineDash([]);
}

const coachingState={Observed:'직접 관측',Smoothed:'평활 좌표',Estimated:'추정',Unavailable:'측정 불가'};
const coachingUnit=unit=>unit==='torso'?'몸통 길이':unit;
function coachingFinding(f){
    const item=el('article',undefined,'panel');
    item.append(el('h3',f.label),el('p',f.observation));
    if(f.valueA!=null||f.valueB!=null)item.append(el('p',
        'A '+number(f.valueA)+' · B '+number(f.valueB)+' '+coachingUnit(f.unit)+' · 근거 '+number(f.evidence)+' · '+(coachingState[f.state]??f.state),'muted'));
    if(f.basis)item.append(el('p',f.basis,'muted'));
    item.append(el('p',f.review),el('small','규칙 '+f.rule));
    const controls=el('div',undefined,'toolbar');
    if(f.frameA!=null||f.frameB!=null)controls.append(frameButton(f.frameA,f.frameB,f.joint,'관측'));
    if(f.referenceFrameA!=null||f.referenceFrameB!=null)controls.append(frameButton(f.referenceFrameA,f.referenceFrameB,f.joint,'기준'));
    item.append(controls);
    return item;
}
function frameButton(a,b,joint,prefix){
    const btt=el('button',prefix+' 프레임 · '+[a==null?'':'A '+a,b==null?'':'B '+b].filter(Boolean).join(' / '));
    btt.onclick=()=>jumpTo(a,b,joint);
    return btt;
}
function phaseView(phase,slot){
    const panel=el('details',undefined,'panel'), title=phase.label+' · '+(phase.duration==null?'시간 확인 불가':number(phase.duration)+' s');
    panel.append(el('summary',title),el('p',phase.basis+(phase.evidence==null?'':' · 구간 근거 '+number(phase.evidence)),'muted'));
    if(phase.reason)panel.append(el('p',phase.reason));
    if(phase.observation)panel.append(el('p',phase.observation));
    for(const [label,frame] of [['시작',phase.startFrame],['종료',phase.endFrame]])if(frame!=null)
        panel.append(frameButton(slot==='a'?frame:null,slot==='b'?frame:null,null,label));
    if(!phase.features.length)return panel;
    const wrap=el('div',undefined,'table-wrap'), table=el('table'), head=el('tr');
    for(const h of ['지표','첫 관측','마지막','최대','변화','근거와 관측 범위'])head.append(el('th',h));
    table.append(head);
    for(const f of phase.features){
        const row=el('tr'), mark=f.peakFrame??f.firstFrame;
        const cell=el('td',f.label);
        if(mark!=null)cell.append(frameButton(slot==='a'?mark:null,slot==='b'?mark:null,featureJoint(f.id),'근거'));
        row.append(cell);
        for(const v of [f.first,f.last,f.peak,f.change])row.append(el('td',v==null?'—':number(v)+' '+coachingUnit(f.unit)));
        row.append(el('td',f.reason||(coachingState[f.state]??f.state)+' · '+number(f.evidence)+' · '+number(f.coverage*100)+'% · '+f.basis));
        table.append(row);
    }
    wrap.append(table);panel.append(wrap);return panel;
}
function featureJoint(id){
    if(id==='kneeHeight'||id==='frontKnee')return 'frontKnee';
    if(id.startsWith('elbow'))return 'throwElbow';
    if(id.startsWith('head'))return 'nose';
    if(id.startsWith('wrist'))return 'throwWrist';
    if(id==='pelvisLine'||id==='balance')return 'hip';
    if(id==='stride')return 'ankle';
    return 'shoulder';
}
function coachingRender(){
    const report=data.coaching;
    visualPanel.classList.toggle('hidden',!report||(!report.a.frames.length&&!report.b.frames.length));
    coachingSection.replaceChildren(el('h2','투구 코칭 리포트'));
    if(!report){coachingSection.append(el('p','코칭 리포트를 생성하려면 원본 영상을 다시 분석하세요.'));return;}
    const bar=el('div',undefined,'toolbar');
    for(const [format,label] of [['json','코칭 JSON'],['coaching-csv','코칭 CSV'],['html','인쇄용 HTML']]){
        const button=el('button',label);button.disabled=!online;
        button.onclick=async()=>{
            try{
                const response=await api('/api/export/'+format,data);
                const url=URL.createObjectURL(await response.blob()), anchor=el('a');
                anchor.href=url;anchor.download='pitch-coaching.'+(format==='coaching-csv'?'csv':format);
                anchor.click();setTimeout(()=>URL.revokeObjectURL(url),1000);
            }catch(e){message(e.message);}
        };bar.append(button);
    }
    const print=el('button','리포트 인쇄');
    print.onclick=()=>{
        document.body.classList.add('print-coaching');
        const opened=[...coachingSection.querySelectorAll('details:not([open])')];
        for(const panel of opened)panel.open=true;
        window.print();
        for(const panel of opened)panel.open=false;
        document.body.classList.remove('print-coaching');
    };
    bar.append(print);coachingSection.append(bar,el('p',report.summary),el('p',report.comparisonBasis,'notice'));
    if(report.largestFrameDifference)coachingSection.append(el('h2','진행률 기준 각도 차이'),coachingFinding(report.largestFrameDifference));
    coachingSection.append(el('h2','개선 후보'));
    if(!report.candidates.length)coachingSection.append(el('p','자동 개선 후보를 제시할 관측 근거가 부족합니다.'));
    for(const f of report.candidates)coachingSection.append(coachingFinding(f));
    coachingSection.append(el('h2','A/B 비교 근거'));
    const comparisons=el('div',undefined,'grid');
    for(const f of report.comparisons)comparisons.append(coachingFinding(f));
    coachingSection.append(comparisons,el('h2','투구 구간별 측정'));
    const slots=el('div',undefined,'grid');
    for(const id of ['a','b']){
        const col=el('div');col.append(el('h3',id.toUpperCase()+' 투구'));
        for(const phase of report[id].phases)col.append(phaseView(phase,id));
        for(const f of report[id].findings)col.append(coachingFinding(f));
        slots.append(col);
    }
    coachingSection.append(slots,el('h2','측정 조건'));
    const limitations=el('ul');for(const line of report.limitations)limitations.append(el('li',line));
    coachingSection.append(limitations);
    if(lastReportId!==data.analysisId){lastReportId=data.analysisId;fixedFrames=null;lastVisualKey='';}
}
const coachingStyle=el('style',
    '@media print{body.print-coaching main>section:not(#coaching),body.print-coaching footer{display:none!important}body.print-coaching #coaching{display:block!important}body.print-coaching .grid{display:block}body.print-coaching .panel{background:white;color:black;break-inside:auto}body.print-coaching p,body.print-coaching small{color:black}}');
document.head.append(coachingStyle);
const renderDashboard=render;
render=function(){renderDashboard();coachingRender();};
requestAnimationFrame(visualTick);
