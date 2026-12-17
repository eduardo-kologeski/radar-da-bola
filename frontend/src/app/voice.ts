import {Component,input,signal,OnDestroy} from '@angular/core';
import {FormsModule} from '@angular/forms';

@Component({
  selector:'app-voice',
  imports:[FormsModule],
  template:`
    <h3>Narração brasileira</h3>
    <p>Kokoro • Alex • Processamento local</p>
    <form (ngSubmit)="start()">
      <label>Velocidade
        <input type="number" name="speed" min="0.7" max="1.3" step="0.01" [(ngModel)]="speed" required>
      </label>
      <label>Pausa entre cenas (ms)
        <input type="number" name="pause" min="0" max="1500" step="1" [(ngModel)]="pause" required>
      </label>
      <label>Pronúncias opcionais em IPA
        <textarea name="phonemes" rows="2" placeholder="Grêmio=ɡrˈemjʊ" [(ngModel)]="phonemes"></textarea>
        <small>Uma palavra por linha, seguida de = e da pronúncia.</small>
      </label>
      <button [disabled]="busy()">{{busy() ? 'Gerando…' : 'Gerar narração'}}</button>
    </form>
    <p role="status">{{message()}}</p>
    @if (audio(); as url) {
      <audio [src]="url" controls preload="metadata"></audio>
      <a [href]="url" download="radar.wav">Baixar WAV</a>
    }
  `,
  styles:[`textarea,audio{box-sizing:border-box;width:100%;margin:10px 0;display:block}
    textarea{padding:12px;background:#132621;color:white;border:1px solid #537268;border-radius:8px}
    a{color:#53efa4}button:disabled{opacity:.6}small{letter-spacing:normal;font-weight:400}`]
})
export class Voice implements OnDestroy {
  articleId=input.required<number>();
  key=input.required<string>();
  scenes=input.required<unknown[]>();
  speed=0.92;
  pause=200;
  phonemes='';
  busy=signal(false);
  audio=signal('');
  message=signal('');
  job=signal('');
  private timer?:ReturnType<typeof setTimeout>;
  private controller=new AbortController();

  private clear() {
    clearTimeout(this.timer);
    if(this.audio()) URL.revokeObjectURL(this.audio());
    this.audio.set('');
    this.job.set('');
  }

  ngOnDestroy() { this.controller.abort(); this.clear(); }

  async start() {
    if(this.busy()) return;
    this.clear();
    const pronunciations:Record<string,string>=Object.create(null);
    for(const row of this.phonemes.split('\n').filter(row=>row.trim())) {
      const parts=row.split('=').map(v=>v.trim());
      if(parts.length!==2 || !parts[0] || !parts[1]) {
        this.message.set('Confira as pronúncias. Exemplo Grêmio=ɡrˈemjʊ');
        return;
      }
      pronunciations[parts[0]]=parts[1];
    }
    this.busy.set(true);
    this.message.set('Conferindo o roteiro e as fontes…');
    await this.request('/api/v1/articles/'+this.articleId()+'/voice',
      JSON.stringify({scenes:this.scenes(),speed:this.speed,pauseMs:this.pause,pronunciations}));
  }

  private async request(path:string,body?:string) {
    const headers={Authorization:'Bearer '+this.key(),'Content-Type':'application/json'};
    const signal=this.controller.signal;
    try {
      const response=await fetch(path,{method:body?'POST':'GET',headers,body,signal,cache:'no-store'});
      if(!response.ok) {
        const errors:Record<number,string>={
          400:'Revise a configuração ou gere novamente o roteiro.',
          409:'As fontes mudaram. Verifique o resultado novamente.',
          429:'Há outra narração em andamento. Tente novamente em alguns minutos.',
          507:'Espaço insuficiente no worker.'
        };
        throw new Error(errors[response.status] || 'Serviço indisponível. Tente novamente.');
      }
      const data=await response.json();
      if(!/^[a-f0-9]{64}$/.test(data.id)) throw new Error('Resposta de voz inválida.');
      const base='/api/v1/voice/'+data.id;
      if(data.state==='running') {
        this.message.set('Sintetizando a voz. Mantenha esta notícia aberta.');
        this.timer=setTimeout(()=>void this.request(base),3000);
        return;
      }
      if(data.state!=='ready') throw new Error('Falha na síntese. Confira os modelos e tente novamente.');
      const file=await fetch(base+'/audio',{headers,signal});
      if(!file.ok) throw new Error('Falha ao baixar a narração.');
      const blob=await file.blob();
      if(signal.aborted) return;
      this.audio.set(URL.createObjectURL(blob));
      this.job.set(data.id);
      this.message.set('Narração concluída.');
    } catch(error) {
      this.message.set(error instanceof Error && !(error instanceof TypeError) ? error.message : 'Erro de conexão.');
    }
    this.busy.set(false);
  }
}
