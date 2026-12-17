import {Component,input,signal,OnDestroy} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {Film} from './film';
import {activeCaption, Caption, captions, webvtt} from './captions';

@Component({
  selector:'app-voice',
  imports:[FormsModule,Film],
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
      <div class="preview" aria-label="Prévia das legendas">
        @if (current(); as caption) {
          @for (word of caption.group; track $index) {
            <span [class.active]="caption.position===$index">{{word.text}}</span>
          }
        }
      </div>
      <audio #player [src]="url" controls preload="metadata"
        (play)="sync(player)" (seeked)="sync(player)" (pause)="sync(player)"
        (ended)="sync(player)"></audio>
      <a [href]="url" download="radar.wav">Baixar WAV</a>
      <a [href]="subtitles()" download="radar.vtt">Baixar legendas</a>
      <h3>Vídeo vertical</h3>
      <p>Áudio de {{duration()}} segundos. O vídeo seguirá essa duração.</p>
      @if(duration()<65 || duration()>90){
        <p>Fora do intervalo preferido de 65 a 90 segundos. Ajuste a velocidade e gere a voz novamente se desejar.</p>
      }
      <label>Trilha
        <select [(ngModel)]="track">
          <option value="beethoven-9">Beethoven • Sinfonia nº 9</option>
          <option value="off">Sem música</option>
        </select>
      </label>
      <label><input type="checkbox" [(ngModel)]="effects"> Efeitos de transição</label>
      @for (variant of [job()+track+effects];track variant) {
        <app-film [key]="key()" [path]="'/api/v1/articles/'+articleId()+'/films'"
          [payload]="{voice:voiceRequest,voiceId:job(),track,effects}" label="Renderizar vídeo completo" />
      }
    }
  `,
  styles:[`textarea,audio{box-sizing:border-box;width:100%;margin:10px 0;display:block}
    textarea{padding:12px;background:#132621;color:white;border:1px solid #537268;border-radius:8px}
    a{color:#53efa4;margin-right:18px}button:disabled{opacity:.6}small{letter-spacing:normal;font-weight:400}
    .preview{display:flex;flex-wrap:wrap;justify-content:center;align-items:center;min-height:90px;
      padding:12px;background:#06110e;border-radius:12px;font-weight:800;font-size:clamp(17px,4vw,26px)}
    .preview span{padding:4px 6px;overflow-wrap:anywhere;max-width:100%;border-radius:5px}
    .active{background:#ffda49;color:#06110e}
    select{display:block;padding:12px;border-radius:8px;background:#132621;color:white;width:100%;margin:8px 0}
    input[type=checkbox]{display:inline;width:auto;accent-color:#53efa4}`]
})
export class Voice implements OnDestroy {
  articleId=input.required<number>();
  key=input.required<string>();
  scenes=input.required<{narration:string}[]>();
  speed=0.85;
  voiceRequest?:object;
  duration=signal(0);
  track='beethoven-9';
  effects=true;
  pause=200;
  phonemes='';
  busy=signal(false);
  audio=signal('');
  message=signal('');
  job=signal('');
  subtitles=signal('');
  current=signal<Caption|null>(null);
  private words:Caption[]=[];
  private animation?:number;

  sync(player:HTMLAudioElement) {
    if(this.animation!==undefined) cancelAnimationFrame(this.animation);
    this.current.set(activeCaption(this.words,player.currentTime));
    if(!player.paused && !player.ended) {
      this.animation=requestAnimationFrame(()=>this.sync(player));
    }
  }
  private timer?:ReturnType<typeof setTimeout>;
  private controller=new AbortController();

  private clear() {
    clearTimeout(this.timer);
    if(this.animation!==undefined) cancelAnimationFrame(this.animation);
    if(this.subtitles()) URL.revokeObjectURL(this.subtitles());
    this.subtitles.set('');
    this.current.set(null);
    this.words=[];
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
    this.voiceRequest={scenes:this.scenes(),speed:this.speed,pauseMs:this.pause,pronunciations};
    await this.request('/api/v1/articles/'+this.articleId()+'/voice',JSON.stringify(this.voiceRequest));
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
      const [file,timing]=await Promise.all(['/audio','/timeline'].map(suffix=>
        fetch(base+suffix,{headers,signal})));
      if(!file.ok || !timing.ok) throw new Error('Falha ao baixar a narração e as legendas.');
      const [blob,scenes]=await Promise.all([file.blob(),timing.json()]);
      if(signal.aborted) return;
      this.words=captions(scenes,this.scenes().map(scene=>scene.narration));
      this.duration.set(Math.round(scenes.at(-1).end*100)/100);
      this.subtitles.set(URL.createObjectURL(new Blob([webvtt(this.words)],{type:'text/vtt'})));
      this.audio.set(URL.createObjectURL(blob));
      this.job.set(data.id);
      this.message.set('Narração concluída.');
    } catch(error) {
      this.message.set(error instanceof Error && !(error instanceof TypeError) ? error.message : 'Erro de conexão.');
    }
    this.busy.set(false);
  }
}
