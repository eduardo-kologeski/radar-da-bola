import {Component,input,signal,OnDestroy} from '@angular/core';

@Component({
  selector:'app-film',
  template:`
    <button type="button" [disabled]="busy()" (click)="start()">{{busy()?'Renderizando…':label()}}</button>
    @if(busy()){<progress max="100" [value]="progress()"></progress>}
    <p role="status">{{message()}}</p>
    @if(url();as video) {
      <video controls playsinline [src]="video"></video>
      <a [href]="video" download="radar.mp4">Baixar MP4</a>
    }
  `,
  styles:[`
    :host{display:block;margin:16px 0}video{display:block;margin:10px auto;width:min(100%,330px);border-radius:12px}
    a{color:#53efa4}progress{margin:12px 0;display:block;width:100%;accent-color:#53efa4}
  `]
})
export class Film implements OnDestroy {
  key=input.required<string>();
  path=input.required<string>();
  payload=input.required<unknown>();
  label=input('Gerar prévia MP4');
  busy=signal(false);
  progress=signal(0);
  message=signal('');
  url=signal('');
  private controller=new AbortController();
  private timer?:ReturnType<typeof setTimeout>;

  ngOnDestroy(){
    this.controller.abort();
    clearTimeout(this.timer);
    if(this.url()) URL.revokeObjectURL(this.url());
  }

  async start(){
    if(this.busy()) return;
    if(this.url()) URL.revokeObjectURL(this.url());
    this.url.set('');
    this.busy.set(true);
    this.progress.set(0);
    this.message.set('Conferindo dados…');
    await this.poll(this.path(),JSON.stringify(this.payload()));
  }

  private async poll(path:string,body?:string){
    const headers={Authorization:'Bearer '+this.key(),'Content-Type':'application/json'};
    const signal=this.controller.signal;
    try {
      const response=await fetch(path,{method:body?'POST':'GET',body,headers,signal,cache:'no-store'});
      const errors:Record<number,string>={
        409:'Os dados ou o catálogo mudaram. Consulte novamente.',
        422:'A duração ou o conteúdo não atende ao perfil de vídeo.',
        429:'Outra renderização em andamento. Tente novamente em alguns minutos.',
        507:'Espaço insuficiente no worker.'
      };
      if(!response.ok) throw new Error(errors[response.status] || 'Falha ao solicitar o vídeo.');
      const data=await response.json();
      if(!/^[a-f0-9]{64}$/.test(data.id)) throw new Error('Resposta de vídeo inválida.');
      const base='/api/v1/films/'+data.id;
      if(data.state==='running'){
        this.progress.set(data.progress??0);
        this.message.set('Renderizando • '+this.progress()+'%');
        this.timer=setTimeout(()=>void this.poll(base),2500);
        return;
      }
      if(data.state!=='ready') throw new Error('A renderização falhou. Tente novamente.');
      const file=await fetch(base+'/mp4',{headers,signal});
      if(!file.ok) throw new Error('Falha ao baixar o MP4.');
      const blob=await file.blob();
      if(signal.aborted) return;
      this.url.set(URL.createObjectURL(blob));
      this.message.set('MP4 pronto • 1080 × 1920 • 30 fps');
    } catch(error){
      this.message.set(error instanceof Error && !(error instanceof TypeError)?error.message:'Erro de conexão.');
    }
    this.busy.set(false);
  }
}
