import {TemplatePreview} from './template-preview';
import {Component, input, signal} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {DatePipe} from '@angular/common';

interface Snapshot {
  source:string; retrieved:string; partial:boolean; round:number; through:string;
  standings:{team:string; points:number; games:number; wins:number; draws:number; losses:number; difference:number}[];
  matches:{home:string; away:string; homeGoals:number; awayGoals:number; round:number; date:string}[];
}

@Component({
  selector:'app-standings',
  imports:[FormsModule,DatePipe,TemplatePreview],
  template:`
    <h2 id="tabela">Brasileirão • Série A</h2>
    <form (ngSubmit)="load()">
      <label>Até o fim do dia<input type="date" min="2025-01-01" max="2026-12-31" required name="day" [(ngModel)]="day"></label>
      <label>Até a rodada<input type="number" required min="1" max="38" name="round" [(ngModel)]="round"></label>
      <button [disabled]="busy()">Consultar</button>
    </form>
    <p role="status">{{message()}}</p>
    @if (snapshot(); as data) {
      <p>Até {{data.through | date:'dd/MM/yyyy'}} • Rodada {{data.round}} • {{data.matches.length}} jogos</p>
      @if (data.partial) { <p>Recorte parcial. Há partidas sem resultado ou fora da data escolhida.</p> }
      <app-template-preview [games]="data.matches" [key]="key()" />
      <div class="scroll">
        <table>
          <caption>Classificação calculada sem punições ou desempates disciplinares</caption>
          <thead><tr><th>Clube</th><th>Pts</th><th>J</th><th>V</th><th>E</th><th>D</th><th>SG</th></tr></thead>
          <tbody>
          @for (row of data.standings; track row.team) {
            <tr><td>{{row.team}}</td><td>{{row.points}}</td><td>{{row.games}}</td><td>{{row.wins}}</td>
              <td>{{row.draws}}</td><td>{{row.losses}}</td><td>{{row.difference}}</td></tr>
          }
          </tbody>
        </table>
      </div>
      <details><summary>Resultados no recorte</summary>
        @for (match of data.matches; track $index) {
          <p>{{match.date | date:'dd/MM'}} • R{{match.round}} • {{match.home}} {{match.homeGoals}} × {{match.awayGoals}} {{match.away}}</p>
        }
      </details>
      <p><a [href]="data.source" target="_blank" rel="noreferrer">OpenFootball</a> • Consulta em {{data.retrieved | date:'dd/MM/yyyy HH:mm'}}</p>
    }
  `,
  styles:[`
    h2{margin-top:3rem}.scroll{overflow:auto}table{width:100%;border-collapse:collapse}
    td,th{padding:8px;border-bottom:1px solid #294137;text-align:right}
    td:first-child,th:first-child{text-align:left}caption{padding-bottom:12px;color:#bccdc6}
    td:nth-child(2),a{color:#53efa4}summary{margin-top:18px;cursor:pointer}
  `]
})
export class Standings {
  key = input.required<string>();
  day = '2025-12-31';
  round = 38;
  busy = signal(false);
  message = signal('');
  snapshot = signal<Snapshot|null>(null);

  async load() {
    if (this.busy()) return;
    this.snapshot.set(null);
    this.busy.set(true);
    this.message.set('Consultando resultados…');
    try {
      const query = new URLSearchParams({through:this.day,round:String(this.round)});
      const response = await fetch('/api/v1/football/serie-a/'+this.day.slice(0,4)+'?'+query,
        {headers:{Authorization:'Bearer '+this.key()}});
      if (!response.ok) {
        this.message.set(response.status===400 ? 'Confira a rodada e a data. Escolha um dia já alcançado.' :
          response.status===404 ? 'Sem jogos no período.' : 'Dados indisponíveis. Tente novamente mais tarde.');
        return;
      }
      this.snapshot.set(await response.json());
      this.message.set('');
    } catch { this.message.set('Não foi possível consultar a API.'); }
    finally { this.busy.set(false); }
  }
}
