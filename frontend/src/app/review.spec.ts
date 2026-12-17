import {TestBed} from '@angular/core/testing';
import {afterEach, expect, it, vi} from 'vitest';
import {Review} from './review';

afterEach(()=>vi.unstubAllGlobals());

it('prevents old approvals from generating a script and clears stale results',async ()=>{
  const fixture=TestBed.createComponent(Review);
  fixture.componentRef.setInput('key','test');
  fixture.componentRef.setInput('articleId',9);
  const page=fixture.componentInstance;
  const fetch=vi.fn()
    .mockResolvedValueOnce({ok:true,json:async()=>[{confirmed:true}]})
    .mockResolvedValueOnce({ok:true,json:async()=>({confirmed:true})})
    .mockResolvedValueOnce({status:409,json:async()=>({confirmed:false})});
  vi.stubGlobal('fetch',fetch);
  await page.load(false);
  await page.generate();
  expect(fetch).toHaveBeenCalledTimes(1);
  await page.load(true);
  await page.generate();
  expect(page.plan()).toBeNull();
  expect(page.reports()[0].confirmed).toBe(false);
  expect(page.message()).toContain('bloqueado');
});
