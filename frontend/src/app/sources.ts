import {Standings} from './standings';
import {News} from './news';
import {Component, input, signal} from '@angular/core';
import {FormsModule} from '@angular/forms';

interface Source { id?: number; name: string; url: string; enabled: boolean; }
const blank = (): Source => ({name: '', url: '', enabled: false});

@Component({
  selector: 'app-sources',
  imports: [FormsModule, News, Standings],
  template: `
    <app-news [key]="key()" [sources]="items()" />
    <app-standings [key]="key()" />
    <h2 id="fontes">Fontes esportivas</h2>
    <form (ngSubmit)="save(draft)">
      <label>Nome<input required maxlength="100" name="name" [(ngModel)]="draft.name"></label>
      <label>Endereço HTTPS<input required type="url" name="url" maxlength="1024" [(ngModel)]="draft.url"></label>
      <button [disabled]="busy()">{{draft.id ? 'Salvar alterações' : 'Cadastrar inativa'}}</button>
      @if (draft.id) { <button type="button" (click)="reset()">Cancelar</button> }
    </form>
    <p role="status">{{message()}}</p>
    @for (source of items(); track source.id) {
      <section>
        <div><b>{{source.name}}</b><br>{{source.url}}</div>
        <button [disabled]="busy()" (click)="edit(source)">Editar</button>
        <button [disabled]="busy() || !!draft.id" (click)="toggle(source)">
          {{source.enabled ? 'Desativar' : 'Ativar'}}
        </button>
      </section>
    } @empty { <p>Nenhuma fonte carregada.</p> }
  `,
  styles: ['div {overflow-wrap:anywhere; flex:1 1 220px} h2 {margin-top:52px}']
})
export class Sources {
  key = input.required<string>();
  items = signal<Source[]>([]);
  busy = signal(false);
  message = signal('');
  draft = blank();

  ngOnInit() { void this.save(); }
  edit(source: Source) { this.draft = {...source}; }
  reset() { this.draft = blank(); }
  toggle(source: Source) { void this.save({...source, enabled: !source.enabled}); }

  async save(source?: Source) {
    if (this.busy()) return;
    this.busy.set(true);
    this.message.set('');
    const headers = {Authorization: 'Bearer ' + this.key(), 'Content-Type': 'application/json'};
    const base = '/api/v1/sources';
    try {
      if (source) {
        const result = await fetch(source.id ? base + '/' + source.id : base, {
          headers, method: source.id ? 'PUT' : 'POST', body: JSON.stringify(source)
        });
        if (result.status === 409) return this.message.set('Endereço já cadastrado.');
        if (result.status === 400) return this.message.set('Confira o nome e o endereço HTTPS.');
        if (!result.ok) throw new Error();
        if (source === this.draft) this.reset();
        this.message.set('Fonte salva.');
      }
      const response = await fetch(base, {headers, cache:'no-store'});
      if (!response.ok) throw new Error();
      this.items.set(await response.json());
    } catch {
      this.message.set('Falha de comunicação. Verifique os serviços e recarregue as fontes.');
    } finally {
      this.busy.set(false);
    }
  }
}
