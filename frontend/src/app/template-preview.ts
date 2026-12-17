import {Film} from './film';
import {Component,input,signal} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {DatePipe} from '@angular/common';

interface Game { home:string; away:string; homeGoals:number; awayGoals:number; round:number; date:string; }
interface Template {id:string;name?:string;version:number;role:string;accent:string;animation:string;
  minSeconds:number;maxSeconds:number;}

@Component({
  selector:'app-template-preview',
  imports:[FormsModule,DatePipe,Film],
  template:`
    <details>
      <summary (click)="reload()">Prévia dos templates</summary>
      <p role="status">{{error()}}</p>
      <button type="button" (click)="reload()">Atualizar catálogo</button>
      <label>Composição
        <select [(ngModel)]="choice" (ngModelChange)="replay()">
          @for (t of catalog();track t.id) {
            <option [ngValue]="t">{{t.name || t.id}} • v{{t.version}}</option>
          }
        </select>
      </label>
      <label>Partida no recorte
        <select [(ngModel)]="index" (ngModelChange)="replay()">
          @for (match of games();track $index) {
            <option [ngValue]="$index">{{match.date | date:'dd/MM'}} • {{match.home}} × {{match.away}}</option>
          }
        </select>
      </label>
      @if(choice && games()[index];as game) {
        @for(key of [sequence()];track key) {
          <div class="stage" [style.--accent]="choice.accent">
            <strong>◉ RADAR DA BOLA</strong>
            <div class="rings"></div>
            <section [class]="choice.animation">
              <b>RODADA {{game.round}}</b>
              @switch(choice.role) {
                @case('classificação') {
                  <h3>Top 5</h3>
                  <p>O MP4 calcula a tabela até o dia e a rodada da partida.</p>
                }
                @case('abertura') { <h3>Brasileirão</h3><p>{{game.home}} × {{game.away}}</p> }
                @case('placar') {
                  <p>{{game.home}}</p>
                  <h3>{{game.homeGoals}} × {{game.awayGoals}}</h3>
                  <p>{{game.away}}</p>
                }
                @case('retrospecto') {
                  <h3>Gols</h3>
                  <p>{{game.home}} • {{game.homeGoals}}</p>
                  <div class="bar" [style.width.%]="width(game.homeGoals,game.awayGoals)"></div>
                  <p>{{game.away}} • {{game.awayGoals}}</p>
                  <div class="bar" [style.width.%]="width(game.awayGoals,game.homeGoals)"></div>
                }
                @case('análise') { <h3>{{game.homeGoals === game.awayGoals ? 'Empate' : 'Vitória'}}</h3>
                  <p>{{game.homeGoals === game.awayGoals ? 'Um ponto para cada equipe' :
                    game.homeGoals > game.awayGoals ? game.home : game.away}}</p> }
                @case('encerramento') { <h3>Qual foi o lance decisivo?</h3><p>Comente</p> }
              }
            </section>
            <footer>PRÉVIA • {{game.date | date:'dd/MM/yyyy'}}</footer>
          </div>
        }
        <p>{{choice.id}} • {{choice.minSeconds}} a {{choice.maxSeconds}} s</p>
        <button type="button" (click)="replay()">Repetir animação</button>
        @for (variant of [choice]; track variant.id + index + variant.version) {
          <app-film [key]="key()" path="/api/v1/templates/preview"
            [payload]="{game,templateId:variant.id,version:variant.version}" />
        }
      }
    </details>
  `,
  styles:[`
    details, label{display:block;margin:20px 0}summary{cursor:pointer;margin-bottom:16px}
    select{display:block;width:100%;padding:10px;color:white;background:#132621;border:1px solid #537268;border-radius:8px}
    .stage{position:relative;isolation:isolate;overflow:hidden;text-align:center;margin:auto;
      width:min(100%,320px);aspect-ratio:9/16;background:linear-gradient(145deg,#081411,#0f493a);border-radius:16px}
    .rings{position:absolute;inset:21% -6% auto;aspect-ratio:1;border:2px dashed var(--accent);
      border-radius:50%;opacity:.25;animation:spin 18s linear infinite;z-index:-1}
    .stage strong,.stage footer{position:absolute;left:0;right:0;top:7%;color:var(--accent)}
    .stage footer{top:87%;font-size:12px;letter-spacing:.13em}
    .stage section{display:block;border:none;position:absolute;inset:20% 8% 18%;align-content:center;overflow-wrap:anywhere}
    .stage h3{font-size:32px;line-height:1.1;margin:14px 0;color:var(--accent)}
    .stage p{font-size:19px;margin:10px 0;color:white}
    .bar{height:10px;background:var(--accent);animation:grow 1s both;transform-origin:left}
    .zoom{animation:zoom .7s both}.slide{animation:slide .7s both}.fade{animation:fade .8s both}
    @keyframes grow{from{transform:scaleX(0)}}@keyframes spin{to{transform:rotate(360deg)}}
    @keyframes slide{from{transform:translateX(110%);opacity:0}}
    @keyframes zoom{from{transform:scale(.55);opacity:0}}@keyframes fade{from{opacity:0}}
    @media(prefers-reduced-motion:reduce){.stage *{animation:none!important}}
  `]
})
export class TemplatePreview {
  key=input.required<string>();
  games=input.required<Game[]>();
  catalog=signal<Template[]>([]);
  error=signal('');
  choice?:Template;
  index=0;
  sequence=signal(0);
  replay(){this.sequence.update(v=>v+1);}
  width(value:number,other:number){return value*100/Math.max(1,value,other);}
  async reload(){
    try {
      const response=await fetch('/api/v1/templates',{headers:{Authorization:'Bearer '+this.key()},cache:'no-store'});
      if(!response.ok) throw new Error();
      const items:Template[]=await response.json();
      this.catalog.set(items);
      this.choice=items.find(t=>t.id===this.choice?.id) ?? items[0];
      this.error.set('');
      this.replay();
    } catch {
      this.choice=undefined;
      this.catalog.set([]);
      this.error.set('Catálogo indisponível ou inválido.');
    }
  }
}
