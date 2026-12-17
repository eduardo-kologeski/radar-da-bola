import {TestBed} from '@angular/core/testing';
import {afterEach,expect,it,vi} from 'vitest';
import {Voice} from './voice';

afterEach(()=>{vi.unstubAllGlobals();vi.useRealTimers();});
function setup() {
  const fixture=TestBed.createComponent(Voice);
  fixture.componentRef.setInput('articleId',3);
  fixture.componentRef.setInput('scenes',[]);
  fixture.componentRef.setInput('key','demo');
  return fixture.componentInstance;
}
it('rejects malformed pronunciations before sending audio',async()=>{
  const page=setup();
  vi.stubGlobal('fetch',vi.fn());
  page.phonemes='Grêmio';
  await page.start();
  expect(fetch).not.toHaveBeenCalled();
});
it('stops when evidence has changed',async()=>{
  const page=setup();
  vi.stubGlobal('fetch',vi.fn().mockResolvedValue({status:409,ok:false}));
  await page.start();
  expect(page.message()).toContain('fontes');
  expect(page.audio()).toBe('');
  expect(page.busy()).toBe(false);
});
it('stops polling after a worker failure',async()=>{
  vi.useFakeTimers();
  const page=setup();
  const id='a'.repeat(64);
  vi.stubGlobal('fetch',vi.fn()
    .mockResolvedValueOnce({ok:true,json:async()=>({state:'running',id})})
    .mockResolvedValueOnce({ok:true,json:async()=>({state:'failed',id})}));
  await page.start();
  await vi.advanceTimersByTimeAsync(3500);
  expect(page.busy()).toBe(false);
  expect(page.message()).toContain('síntese');
});
