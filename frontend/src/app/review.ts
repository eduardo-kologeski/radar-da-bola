import {Voice} from './voice';
import {Component,input,signal} from '@angular/core';
import {DatePipe} from '@angular/common';

interface Plan {
  model:string;
  promptVersion:string;
  scenes:{role:string;template:string;version:number;narration:string;seconds:number;highlight:string}[];
}

interface Report {
  confirmed:boolean;
  reason:string;
  checkedAt:string;
  evidence:string|null;
  retrieved:string|null;
  sources:{articleId:number;url:string;published:string|null;status:string;claim:string|null}[];
  fact:{date:string;round:number;home:string;away:string;homeGoals:number;awayGoals:number}|null;
  previous:{team:string;games:number;points:number;scored:number;conceded:number}[];
  opinion:string|null;
}

@Component({
  selector:'app-review',
  imports:[DatePipe, Voice],
  template:`
    <button [disabled]="busy()" (click)="load(true)">Verificar resultado</button>
    <button [disabled]="busy()" (click)="load(false)">Histórico</button>
    <p role="status">{{message()}}</p>
    @if (current() && reports()[0]?.confirmed) {
      <button [disabled]="busy()" (click)="generate()">Planejar vídeo</button>
    }
    @if (plan(); as result) {
      <app-voice [articleId]="articleId()" [key]="key()" [scenes]="result.scenes" />
      <h3>Roteiro e cenas</h3>
      <small>{{result.model}} • {{result.promptVersion}} • tempos estimados</small>
      @for (scene of result.scenes; track $index) {
        <article>
          <b>{{$index+1}} • {{scene.role}} • {{scene.seconds}} s</b>
          <p>{{scene.narration}}</p>
          <small>{{scene.template}} v{{scene.version}} • destaque em {{scene.highlight}}</small>
        </article>
      }
    }
    @for (report of reports(); track $index) {
      <article>
        <small>{{report.checkedAt | date:'dd/MM/yyyy HH:mm'}}</small>
        <h3>{{report.confirmed ? 'Notícia corroborada' : 'Produção bloqueada'}}</h3>
        <p>{{report.reason}}</p>
        @if (report.confirmed && report.fact; as game) {
          <b>{{game.home}} {{game.homeGoals}} × {{game.awayGoals}} {{game.away}}</b>
          <p>{{game.date | date:'dd/MM/yyyy'}} • Rodada {{game.round}}</p>
          @for (row of report.previous; track row.team) {
            <div>{{row.team}} • {{row.games}} jogos anteriores • {{row.points}} pts • {{row.scored}} gols feitos e {{row.conceded}} sofridos</div>
          }
          <h4>Leitura esportiva</h4>
          <p>{{report.opinion}}</p>
        }
        <h4>Referências</h4>
        @for (ref of report.sources; track ref.articleId) {
          <p><a [href]="ref.url" target="_blank" rel="noreferrer">{{ref.url}}</a><br>
          {{ref.published | date:'dd/MM/yyyy HH:mm'}} • {{ref.status}} {{ref.claim}}</p>
        }
        @if (report.evidence) {
          <a [href]="report.evidence" target="_blank" rel="noreferrer">Base esportiva</a>
          • {{report.retrieved | date:'dd/MM/yyyy HH:mm'}}
        }
      </article>
    }
  `,
  styles:[`article{border-left:3px solid #53efa4;padding:0 16px;margin:24px 0}
    button{margin:0 10px 10px 0}a{color:#53efa4}h4{margin-bottom:8px}`]
})
export class Review {
  key=input.required<string>();
  articleId=input.required<number>();
  reports=signal<Report[]>([]);
  message=signal('');
  busy=signal(false);
  current=signal(false);
  plan=signal<Plan|null>(null);

  async generate() {
    if(this.busy() || !this.current() || !this.reports()[0]?.confirmed) return;
    this.busy.set(true);
    this.plan.set(null);
    this.message.set('Revalidando fontes e planejando cenas…');
    try {
      const r=await fetch('/api/v1/articles/'+this.articleId()+'/storyboard',{
        method:'POST',headers:{Authorization:'Bearer '+this.key()}
      });
      if(r.status===409) {
        this.reports.set([await r.json()]);
        this.message.set('A apuração mudou. Roteiro bloqueado.');
        return;
      }
      if(!r.ok) throw new Error();
      const data=await r.json();
      this.reports.set([data.review]);
      this.plan.set(data);
      this.message.set('');
    } catch {
      this.message.set('Não foi possível gerar o roteiro. Confira a fonte, o catálogo e o Ollama.');
    } finally { this.busy.set(false); }
  }

  async load(create:boolean) {
    if(this.busy()) return;
    this.busy.set(true);
    this.reports.set([]);
    this.current.set(create);
    this.plan.set(null);
    this.message.set(create?'Cruzando as fontes ativas…':'Carregando histórico…');
    try {
      const r=await fetch('/api/v1/articles/'+this.articleId()+'/reviews',{
        method:create?'POST':'GET',headers:{Authorization:'Bearer '+this.key()},cache:'no-store'
      });
      if(!r.ok) throw new Error();
      const data=await r.json();
      this.reports.set(create?[data]:data);
      this.message.set(this.reports().length?'':'Sem verificações registradas.');
    } catch {
      this.message.set('Verificação indisponível. Confira a fonte ativa e a conexão.');
    } finally { this.busy.set(false); }
  }
}
