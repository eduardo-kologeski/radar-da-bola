export interface Cue {
  text:string;
  start:number;
  end:number;
}

interface Scene {
  start:number;
  end:number;
  words:Cue[];
}

export interface Caption extends Cue {
  group:Cue[];
  position:number;
}

export function captions(scenes:Scene[],script:string[]):Caption[] {
  if (!Array.isArray(scenes) || !scenes.length || scenes.length!==script.length)
    throw new Error('Cenas incompatíveis.');
  let last=0;
  const items:Caption[]=[];
  scenes.forEach((scene,i)=>{
    const tokens=script[i].trim().split(/\s+/);
    if(scene.start!==last || !Number.isFinite(scene.end) || scene.end>240 ||
      !Array.isArray(scene.words) || scene.words.length!==tokens.length)
      throw new Error('Duração ou texto incompatível.');
    let group:Cue[]=[];
    scene.words.forEach((cue,j)=>{
      if(!Number.isFinite(cue.start) || !Number.isFinite(cue.end) || cue.start<last ||
        cue.end<=cue.start || cue.end>scene.end || cue.text!==tokens[j])
        throw new Error('Palavra fora de sincronia.');
      if(group.length===3 || group.reduce((n,w)=>n+w.text.length+1,0)+cue.text.length>26) group=[];
      items.push({...cue,group,position:group.length});
      group.push(cue);
      last=cue.end;
    });
    last=scene.end;
  });
  return items;
}

export function activeCaption(items:Caption[],time:number):Caption|null {
  let start=0,end=items.length;
  while(start<end) {
    const middle=(start+end)>>>1;
    if(items[middle].end<=time) start=middle+1;
    else end=middle;
  }
  const current=items[start];
  return current && current.start<=time ? current : null;
}

function stamp(seconds:number) {
  return new Date(Math.round(seconds*1000)).toISOString().slice(11,23);
}

export function webvtt(items:Caption[]):string {
  return 'WEBVTT\n\n'+items.map(item=>{
    const text=item.group.map((word,i)=>{
      const safe=word.text.replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;');
      return i===item.position ? '<b>'+safe+'</b>' : safe;
    }).join(' ');
    return stamp(item.start)+' --> '+stamp(item.end)+'\n'+text+'\n';
  }).join('\n');
}
