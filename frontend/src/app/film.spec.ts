import {TestBed} from '@angular/core/testing';
import {expect,it,vi} from 'vitest';
import {Film} from './film';

it('polls only a valid film job and reports a failed render',async()=>{
  vi.useFakeTimers();
  const fixture=TestBed.createComponent(Film);
  fixture.componentRef.setInput('key','test');
  fixture.componentRef.setInput('path','/api/v1/templates/preview');
  fixture.componentRef.setInput('payload',{});
  const id='a'.repeat(64);
  const fetch=vi.fn().mockResolvedValueOnce({ok:true,json:async()=>({id,state:'running',progress:48})})
    .mockResolvedValueOnce({ok:true,json:async()=>({id,state:'failed'})});
  vi.stubGlobal('fetch',fetch);
  try {
    const page=fixture.componentInstance;
    await page.start();
    expect(page.progress()).toBe(48);
    await vi.advanceTimersByTimeAsync(3000);
    expect(fetch.mock.calls[1][0]).toBe('/api/v1/films/'+id);
    expect(page.busy()).toBe(false);
    expect(page.url()).toBe('');
  } finally {vi.unstubAllGlobals();vi.useRealTimers();}
});
