import {expect, it, vi} from 'vitest';
import {App} from './app';

it('clears degraded status after unauthorized access', async () => {
  const app = new App();
  vi.stubGlobal('fetch', vi.fn()
    .mockResolvedValueOnce({ok:true,json:async()=>({database:true, worker:false})})
    .mockResolvedValueOnce({status:401}));
  await app.check('test');
  expect(app.rows()[2][1]).toBe(false);
  expect(app.healthy()).toBe(false);
  app.logout();
  expect(app.session()).toBe('');
  expect(app.rows()).toEqual([]);
  await app.check('wrong');
  expect(app.rows()).toEqual([]);
  expect(app.message()).toBe('Chave inválida');
  vi.unstubAllGlobals();
});
