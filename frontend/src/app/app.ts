import {Component, signal} from '@angular/core';

@Component({selector:'app-root', templateUrl:'./app.html'})
export class App {
  rows = signal<[string, boolean][]>([]);
  message = signal('');
  busy = signal(false);

  async check(key: string) {
    if (this.busy()) return;
    this.busy.set(true);
    this.rows.set([]);
    try {
      const response = await fetch('/api/v1/status', {
        headers: {Authorization: 'Bearer ' + key}, cache: 'no-store'
      });
      if (response.status === 401) return this.message.set('Chave inválida');
      if (!response.ok) throw new Error();
      const data = await response.json();
      this.rows.set([['API',true],['PostgreSQL',data.database],['FFmpeg e FFprobe',data.worker]]);
      this.message.set('Consulta às ' + new Date().toLocaleTimeString('pt-BR'));
    } catch {
      this.message.set('API indisponível');
    } finally {
      this.busy.set(false);
    }
  }
}
