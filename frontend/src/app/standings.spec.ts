import {TestBed} from '@angular/core/testing';
import {expect,it,vi} from 'vitest';
import {Standings} from './standings';

it('sends both limits and removes stale data on provider failure',async () => {
  const fixture = TestBed.createComponent(Standings);
  fixture.componentRef.setInput('key','demo');
  const page = fixture.componentInstance;
  const fetch = vi.fn().mockResolvedValueOnce({ok:true,json:async()=>({round:8})})
    .mockResolvedValueOnce({ok:false,status:502});
  vi.stubGlobal('fetch',fetch);
  try {
    page.day='2025-05-15';
    page.round=8;
    await page.load();
    expect(fetch.mock.calls[0][0]).toBe('/api/v1/football/serie-a/2025?through=2025-05-15&round=8');
    expect(page.snapshot()?.round).toBe(8);
    await page.load();
    expect(page.snapshot()).toBeNull();
    expect(page.message()).toContain('indisponíveis');
  } finally { vi.unstubAllGlobals(); }
});
