import {expect,it} from 'vitest';
import {activeCaption,captions,webvtt} from './captions';

const words=[{text:'Um',start:0.2,end:0.5},{text:'a',start:0.5,end:0.6},{text:'zero',start:0.72,end:1}];
const scenes=[{words,start:0,end:1.1}];
it('uses half-open audio timestamps and respects pauses',()=>{
  const list=captions(scenes,['Um a zero']);
  expect(activeCaption(list,0)).toBeNull();
  expect(activeCaption(list,0.5)?.text).toBe('a');
  expect(activeCaption(list,0.64)).toBeNull();
  expect(activeCaption(list,0.9)?.position).toBe(2);
  expect(activeCaption(list,1)).toBeNull();
  expect(webvtt(list)).toContain('00:00:00.720 --> 00:00:01.000\nUm a <b>zero</b>');
});
it('rejects out-of-order words and mismatched scripts',()=>{
  expect(()=>captions(scenes,['Dois a zero'])).toThrow();
  expect(()=>captions([{...scenes[0],words:[words[0],{...words[1],start:.4},words[2]]}],['Um a zero'])).toThrow();
});
