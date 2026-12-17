import {TestBed} from '@angular/core/testing';
import {it,expect,vi} from 'vitest';
import {TemplatePreview} from './template-preview';

it('renders a new score composition on reload and clears an invalid catalog',async()=>{
  const fixture=TestBed.createComponent(TemplatePreview);
  fixture.componentRef.setInput('key','test');
  fixture.componentRef.setInput('games',[{home:'Time A',away:'Time B',homeGoals:2,awayGoals:1,date:'2025-02-01',round:3}]);
  const preview=fixture.componentInstance;
  vi.stubGlobal('fetch',vi.fn()
    .mockResolvedValueOnce({ok:true,json:async()=>[{id:'placar-extra',role:'placar',version:1,animation:'zoom',accent:'#ffdb57'}]})
    .mockResolvedValueOnce({ok:false}));
  try {
    await preview.reload();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.zoom').textContent).toContain('2 × 1');
    expect(preview.choice?.id).toBe('placar-extra');
    await preview.reload();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.stage')).toBeNull();
  } finally { vi.unstubAllGlobals(); }
});
