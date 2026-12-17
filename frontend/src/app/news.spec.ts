import {afterEach, expect, it, vi} from 'vitest';
import {TestBed} from '@angular/core/testing';
import {News} from './news';

afterEach(() => vi.unstubAllGlobals());

function component() {
  const fixture = TestBed.createComponent(News);
  fixture.componentRef.setInput('key','demo');
  fixture.componentRef.setInput('sources',[{id:1,name:'Teste',enabled:true}]);
  fixture.componentInstance.sourceId = 1;
  return fixture.componentInstance;
}

it('imports a feed and refreshes the article list',async () => {
  const fetch = vi.fn().mockResolvedValueOnce({ok:true,json:async()=>({added:1,existing:0})})
    .mockResolvedValueOnce({ok:true,json:async()=>[{title:'Gol'}]});
  vi.stubGlobal('fetch',fetch);
  const page = component();
  await page.load('feed');
  expect(fetch.mock.calls[0][1].body).toBe('{"url":null}');
  expect(page.articles()[0].title).toBe('Gol');
});

it('keeps model errors separate from news',async () => {
  vi.stubGlobal('fetch',vi.fn().mockResolvedValue({ok:false,status:504}));
  const page = component();
  await page.classify(7);
  expect(page.categories()[7]).toContain('esgotado');
  expect(page.classifying()).toBeNull();
});
