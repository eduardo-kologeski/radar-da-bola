import {Sources} from './sources';
import {Component, signal} from '@angular/core';

@Component({imports:[Sources], selector:'app-root', templateUrl:'./app.html'})
export class App {
  session = signal('');
  rows = signal<[string, boolean][]>([]);
  message = signal('');
  busy = signal(false);
  automatic=signal('');

  healthy(){return this.rows().every(row=>row[1]);}
  logout(){
    this.session.set('');
    this.automatic.set('');
    this.rows.set([]);
    this.message.set('');
    history.replaceState(null,'',location.pathname);
  }

  async check(key: string) {
    if (this.busy()) return;
    this.busy.set(true);
    this.rows.set([]);
    this.session.set('');
    try {
      const response = await fetch('/api/v1/status', {
        headers: {Authorization: 'Bearer ' + key}, cache: 'no-store'
      });
      if (response.status === 401) return this.message.set('Chave inválida');
      if (!response.ok) throw new Error();
      const data = await response.json();
      this.session.set(key);
      this.automatic.set(data.dailyLimit ? `Coleta automática a cada 15 min · ${data.activeSources} fontes ativas · até ${data.dailyLimit} vídeos por dia` : 'Modo manual');
      this.rows.set([['API',true],['PostgreSQL',data.database],['FFmpeg e FFprobe',data.worker]]);
      this.message.set('Consulta às ' + new Date().toLocaleTimeString('pt-BR'));
    } catch {
      this.message.set('API indisponível');
    } finally {
      this.busy.set(false);
    }
  }
}
