import {Component,computed,input,signal,OnDestroy} from '@angular/core';
import {DatePipe} from '@angular/common';

interface Job {
  id:number;
  articleId:number;
  title:string;
  phase:string;
  updated:string;
  progress:number;
  error?:string;
  filmId?:string;
}

interface JobDetail {
  quality?:{score:number;approved:boolean;reasons:string[]};
  id:number;
  events:{id:number;phase:string;at:string;detail?:string}[];
  plan?:{scenes:{template:string;narration:string}[]};
  review?:{reason:string;opinion?:string;sources:{url:string;status:string}[]};
}

const labels:Record<string,string>={
  Created:'Na fila',Verifying:'Verificando fontes',Planning:'Planejando cenas',
  Narrating:'Gerando voz',Rendering:'Renderizando',Validating:'Validando vídeo',
  Ready:'Pronto para avaliação',Failed:'Falha',Rejected:'Bloqueado'
};

@Component({
  selector:'app-productions',
  imports:[DatePipe],
  template:`
    <div class="heading">
      <h2 id="producao">Produção</h2>
      <button class="secondary" (click)="refresh()" [disabled]="busy()">Atualizar</button>
    </div>
    @if(jobs().length){
      <nav aria-label="Filtrar produções">
        @for(item of filters;track item.code){
          <button type="button" [attr.aria-pressed]="filter()===item.code"
            (click)="filter.set(item.code)">{{item.title}} · {{count(item.code)}}</button>
        }
      </nav>
    }
    <p role="status">{{message()}}</p>
    @for(job of visible();track job.id){
      <article>
        <div class="heading">
          <strong [class.off]="job.phase==='Failed'||job.phase==='Rejected'">{{label(job.phase)}}</strong>
          <time>{{job.updated | date:'dd/MM HH:mm'}}</time>
        </div>
        <h3>{{job.title}}</h3>
        <progress max="100" [value]="job.progress"></progress> {{job.progress}}%
        @if(job.error){<p class="off">{{job.error}}</p>}
        <div class="actions">
          <button class="secondary" [disabled]="busy()" (click)="details(job.id)">
            {{detail()?.id===job.id?'Ocultar':'Ver etapas'}}
          </button>
          @if(job.phase==='Failed' || job.phase==='Rejected'){
            <button [disabled]="busy()" (click)="retry(job.id)">
              {{job.phase==='Rejected'?'Verificar novamente':'Retomar'}}
            </button>
          }
          @if(job.phase==='Ready' && job.filmId) {
            <button [disabled]="busy()" (click)="open(job.filmId)">Assistir</button>
          }
        </div>
        @if(video() && playing()===job.filmId){
          <video controls playsinline [src]="video()"></video>
          <a [href]="video()" [download]="'radar-'+job.id+'.mp4'">Baixar MP4</a>
        }
        @if(detail();as data){
          @if(data.id===job.id){
            <ol>
              @for(e of data.events;track e.id){
                <li>{{e.at | date:'HH:mm:ss'}} • {{label(e.phase)}} {{e.detail}}</li>
              }
            </ol>
            @if(data.quality;as q){
              <h4>Qualidade técnica · {{q.score}}/100</h4>
              <p>{{q.approved ? 'Aguarda revisão editorial' : 'Produção bloqueada'}}</p>
              @if(q.approved && job.phase==='Ready'){
                <h4>Pacotes para revisão</h4>
                <div class="actions">
                  @for(platform of ['TikTok','Reels','Shorts'];track platform){
                    <button type="button" class="secondary" [disabled]="busy()"
                      (click)="download(job.id,platform.toLowerCase())">{{platform}} · ZIP</button>
                  }
                </div>
              }
              @for(reason of q.reasons; track reason){<p>{{reason}}</p>}
            }
            @if(data.review;as r){
              <h4>Apuração</h4>
              <p>{{r.reason}}</p>
              @for(ref of r.sources;track $index){
                <p><a [href]="ref.url" target="_blank" rel="noreferrer">{{ref.url}}</a> • {{ref.status}}</p>
              }
              @if(r.opinion){<p>Leitura esportiva • {{r.opinion}}</p>}
            }
            @if(data.plan;as plan){
              <h4>Roteiro</h4>
              @for(scene of plan.scenes;track $index){
                <p><b>{{$index+1}} • {{scene.template}}</b><br>{{scene.narration}}</p>
              }
            }
          }
        }
      </article>
    } @empty {
      <p>{{jobs().length ? 'Nenhuma produção neste filtro.' : 'Nenhum vídeo na fila. No modo automático, notícias confirmadas entram aqui.'}}</p>
    }
  `,
  styles:[`
    .heading,.actions{display:flex;align-items:center;gap:12px;flex-wrap:wrap}
    .heading{justify-content:space-between}
    .actions{margin-top:14px}
    nav{display:flex;gap:6px;flex-wrap:wrap}
    nav button{font-size:14px}
    nav button[aria-pressed=false]{background:#132621;color:#ccece1}
    article{border:1px solid #2c5148;background:#102320;padding:20px;border-radius:14px;margin:14px 0;overflow-wrap:anywhere}
    h3{margin:12px 0}time{color:#bccdc6;font-size:.85rem}
    progress{width:calc(100% - 60px);accent-color:#53efa4;vertical-align:middle}
    .secondary{color:#ccece1;border:1px solid #537268;background:transparent}
    a{color:#53efa4}button{padding:9px 14px}button:disabled{opacity:.6}
    video{display:block;width:min(100%,330px);margin:16px auto}
  `]
})
export class Productions implements OnDestroy {
  key=input.required<string>();
  jobs=signal<Job[]>([]);
  filters=[{code:'All',title:'Todas'},{code:'Active',title:'Em andamento'},
    {code:'Ready',title:'Prontas'},{code:'Rejected',title:'Bloqueadas'},{code:'Failed',title:'Falhas'}];
  filter=signal('All');
  visible=computed(()=>this.jobs().filter(job=>this.matches(job,this.filter())));
  private matches(job:Job,code:string) {
    return code==='All' || (code==='Active' ? !['Ready','Failed','Rejected'].includes(job.phase) : job.phase===code);
  }
  count(code:string){return this.jobs().filter(job=>this.matches(job,code)).length;}
  detail=signal<JobDetail|null>(null);
  message=signal('');
  busy=signal(false);
  video=signal('');
  playing=signal('');
  private timer?:ReturnType<typeof setTimeout>;
  private controller=new AbortController();
  label(phase:string){return labels[phase]??phase;}

  ngOnInit(){void this.refresh();}
  ngOnDestroy(){
    this.controller.abort();
    clearTimeout(this.timer);
    if(this.video()) URL.revokeObjectURL(this.video());
  }
  private async request(path:string,method='GET'){
    const result=await fetch('/api/v1/'+path,{method,headers:{Authorization:'Bearer '+this.key()},
      cache:'no-store',signal:this.controller.signal});
    if(!result.ok) throw new Error();
    return result;
  }

  private async run(action:()=>Promise<void>){
    if(this.busy()) return;
    clearTimeout(this.timer);
    this.busy.set(true);
    let again=false;
    try { await action(); }
    catch {this.message.set('Operação indisponível. Atualize a fila antes de tentar de novo.');again=true;}
    finally {
      this.busy.set(false);
      if(!this.controller.signal.aborted){
        const running=again || this.jobs().some(j=>!['Ready','Failed','Rejected'].includes(j.phase));
        this.timer=setTimeout(()=>void this.refresh(),running?5000:60000);
      }
    }
  }

  async refresh(path?:string){
    await this.run(async()=>{
      if(path) {
        await this.request(path,'POST');
        this.filter.set('All');
      }
      this.jobs.set(await (await this.request('productions')).json());
      const current=this.detail();
      if(current) this.detail.set(await (await this.request('productions/'+current.id)).json());
      this.message.set('');
    });
  }
  start(articleId:number){return this.refresh('articles/'+articleId+'/production');}
  retry(id:number){return this.refresh('productions/'+id+'/retry');}
  details(id:number){
    return this.run(async()=>{
      this.detail.set(this.detail()?.id===id?null:await (await this.request('productions/'+id)).json());
    });
  }
  download(id:number,platform:string){
    return this.run(async()=>{
      const result=await this.request('productions/'+id+'/export/'+platform);
      const blob=await result.blob();
      if(this.controller.signal.aborted) return;
      const link=document.createElement('a');
      link.download='radar-'+id+'-'+platform+'.zip';
      link.href=URL.createObjectURL(blob);
      link.click();
      setTimeout(()=>URL.revokeObjectURL(link.href),30000);
    });
  }
  open(id:string){
    return this.run(async()=>{
      if(!/^[0-9a-f]{64}$/.test(id)) throw new Error();
      const blob=await (await this.request('films/'+id+'/mp4')).blob();
      if(this.controller.signal.aborted) return;
      if(this.video()) URL.revokeObjectURL(this.video());
      this.playing.set(id);
      this.video.set(URL.createObjectURL(blob));
    });
  }
}
