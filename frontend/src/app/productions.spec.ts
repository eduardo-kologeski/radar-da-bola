import {TestBed} from '@angular/core/testing';
import {afterEach,expect,it,vi} from 'vitest';
import {Productions} from './productions';

afterEach(()=>{vi.useRealTimers();vi.unstubAllGlobals();});
it('loads an existing job, polls and stops at a terminal state',async()=>{
  vi.useFakeTimers();
  const fixture=TestBed.createComponent(Productions);
  fixture.componentRef.setInput('key','test');
  const fetch=vi.fn()
    .mockResolvedValueOnce({ok:true,json:async()=>[{id:1,phase:'Rendering',progress:77}]})
    .mockResolvedValueOnce({ok:true,json:async()=>[{id:1,phase:'Ready',progress:100}]});
  vi.stubGlobal('fetch',fetch);
  const panel=fixture.componentInstance;
  await panel.refresh();
  expect(panel.jobs()[0].progress).toBe(77);
  await vi.advanceTimersByTimeAsync(12000);
  expect(panel.jobs()[0].phase).toBe('Ready');
  expect(fetch).toHaveBeenCalledTimes(2);
});
it('sends only one request for a double click and allows retry',async()=>{
  const fixture=TestBed.createComponent(Productions);
  fixture.componentRef.setInput('key','test');
  const fetch=vi.fn().mockResolvedValue({ok:true,json:async()=>[{id:1,phase:'Failed'}]});
  vi.stubGlobal('fetch',fetch);
  const panel=fixture.componentInstance;
  await Promise.all([panel.start(42),panel.start(42)]);
  expect(fetch).toHaveBeenCalledTimes(2);
  expect(fetch.mock.calls[0][0]).toBe('/api/v1/articles/42/production');
  await panel.retry(1);
  expect(fetch.mock.calls[2][0]).toBe('/api/v1/productions/1/retry');
});
it('filters active and blocked work separately',()=>{
  const panel=TestBed.createComponent(Productions).componentInstance;
  panel.jobs.set(['Verifying','Rendering','Rejected','Ready','Failed'].map((phase,id)=>({
    id,articleId:id,title:'Teste',phase,updated:'2026-05-01',progress:0
  })));
  expect(panel.count('Active')).toBe(2);
  panel.filter.set('Rejected');
  expect(panel.visible().map(j=>j.id)).toEqual([2]);
});
