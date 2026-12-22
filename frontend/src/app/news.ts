import {Productions} from './productions';
import {Review} from './review';
import {Component, input, signal} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {DatePipe} from '@angular/common';

interface Article {
  id: number;
  url: string;
  title: string;
  origin: string;
  content?: string;
  published?: string;
  collected: string;
}

@Component({
  selector: 'app-news',
  imports: [FormsModule, DatePipe, Review, Productions],
  template: `
    <app-productions #queue [key]="key()" />
    <h2 id="noticias">Notícias</h2>
    <details><summary>Importação manual opcional</summary>
    <form (ngSubmit)="load('url')">
      <label>Fonte ativa
        <select name="source" [(ngModel)]="sourceId">
          <option [ngValue]="0">Selecione uma fonte</option>
          @for (source of sources(); track source.id) {
            @if (source.enabled) { <option [ngValue]="source.id">{{source.name}}</option> }
          }
        </select>
      </label>
      <label>Link da matéria<input type="url" name="url" [(ngModel)]="url" maxlength="1024"></label>
      <button [disabled]="busy() || !valid() || !url.trim()">Importar URL</button>
      <button type="button" [disabled]="busy() || !valid()" (click)="load('feed')">Importar feed</button>
    </form></details>
    <p role="status">{{busy() ? 'Consultando notícias…' : message()}}</p>
    @for (article of articles(); track article.id) {
      <details>
        <summary>{{article.title}}</summary>
        <p>{{article.content || 'Somente referência do feed. Importe a URL para obter o texto.'}}</p>
        <div>Publicação {{(article.published | date:'dd/MM/yyyy HH:mm') || 'desconhecida'}}</div>
        <div>Coleta {{article.collected | date:'dd/MM/yyyy HH:mm'}}</div>
        <div>Origem {{article.origin}}</div>
        <a [href]="article.url" target="_blank" rel="noreferrer">Abrir referência</a>
        <p><button [disabled]="classifying() !== null" (click)="classify(article.id)">
          {{classifying() === article.id ? 'Analisando…' : 'Classificar com IA local'}}
        </button></p>
        <p role="status">{{categories()[article.id]}}</p>
        <button type="button" [disabled]="queue.busy()" (click)="queue.start(article.id)">Produzir em segundo plano</button>
        <app-review [articleId]="article.id" [key]="key()" />
      </details>
    }
  `,
  styles: [`
    h2{margin-top:3rem}select{display:block;width:100%;margin-top:8px;padding:14px;
    border:1px solid #537268;border-radius:9px;color:white;background:#132621;font:inherit}
    details{padding:16px 0;border-top:1px solid #294137;overflow-wrap:anywhere}
    summary{cursor:pointer;font-weight:bold}a{color:#53efa4}button:disabled{opacity:.55}
  `]
})
export class News {
  key = input.required<string>();
  sources = input.required<{id?:number; name:string; enabled:boolean}[]>();
  articles = signal<Article[]>([]);
  message = signal('');
  busy = signal(false);
  sourceId = 0;
  url = '';
  classifying = signal<number|null>(null);
  categories = signal<Record<number,string>>({});

  async classify(id:number) {
    if (this.classifying() !== null) return;
    this.classifying.set(id);
    let message = 'Não foi possível classificar. Confira o Ollama e o modelo local.';
    try {
      const r = await fetch('/api/v1/articles/'+id+'/classify',{
        method:'POST', headers:{Authorization:'Bearer '+this.key()}
      });
      if (r.ok) {
        const data = await r.json();
        message = 'Sugestão de IA • '+data.category+' • '+data.model+' • '+data.promptVersion;
      } else if (r.status === 502) message = 'A resposta do modelo foi rejeitada.';
      else if (r.status === 504) message = 'Tempo de classificação esgotado.';
      else if (r.status === 429) message = 'O modelo está ocupado. Tente novamente.';
    } catch {
      message = 'Serviço indisponível.';
    } finally {
      this.categories.update(values => ({...values,[id]:message}));
      this.classifying.set(null);
    }
  }
  ngOnInit() { void this.load(); }
  valid() { return this.sources().some(s => s.id === this.sourceId && s.enabled); }

  async load(mode?: 'url' | 'feed') {
    if (this.busy() || (mode && !this.valid())) return;
    this.busy.set(true);
    const headers = {Authorization:'Bearer '+this.key(), 'Content-Type':'application/json'};
    try {
      if (mode) {
        const response = await fetch('/api/v1/sources/'+this.sourceId+'/import',{
          method:'POST',headers,body:JSON.stringify({url:mode==='feed' ? null : this.url.trim()})
        });
        if (!response.ok) {
          const errors:Record<number,string> = {
            400:'Use HTTPS e o mesmo domínio da fonte ativa.',
            422:'Formato inválido ou matéria sem texto.',
            502:'Fonte indisponível ou destino bloqueado. Use um link direto.',
            504:'Tempo de consulta esgotado.'
          };
          this.message.set(errors[response.status] || 'Falha na importação.');
          return;
        }
        const result = await response.json();
        this.message.set(result.added+' novas • '+result.existing+' já cadastradas');
      }
      const list = await fetch('/api/v1/articles',{headers,cache:'no-store'});
      if (!list.ok) throw new Error();
      this.articles.set(await list.json());
    } catch {
      this.message.set('Não foi possível atualizar as notícias.');
    } finally {
      this.busy.set(false);
    }
  }
}
