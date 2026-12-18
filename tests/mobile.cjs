// Local touchscreen smoke test. Never persist a logged-in profile or capture user data.
const {chromium}=require('playwright-core');
const {readFileSync}=require('node:fs');
const {X509Certificate,createHash}=require('node:crypto');
const assert=require('node:assert/strict');

async function test(){
  const secret=process.env.ADMIN_TOKEN;
  assert(secret?.length>=24,'Missing test credentials');
  delete process.env.ADMIN_TOKEN;
  const cert=new X509Certificate(readFileSync(process.env.RADAR_TEST_PEM));
  const pin=createHash('sha256').update(cert.publicKey.export({type:'spki',format:'der'})).digest('base64');
  const browser=await chromium.launch({executablePath:process.env.CHROMIUM_PATH,
    args:['--ignore-certificate-errors-spki-list='+pin]});
  try{
    for(const width of [320,390,430]){
      const context=await browser.newContext({viewport:{width,height:780},isMobile:true,hasTouch:true});
      const page=await context.newPage();
      const origin='https://127.0.0.1:5443';
      await page.route('**/*',route=>new URL(route.request().url()).origin===origin?route.continue():route.abort());
      page.setDefaultTimeout(15000);
      await page.goto(origin);
      assert(await page.evaluate(()=>isSecureContext));
      assert.equal(await page.evaluate(async()=> (await fetch('/manifest.webmanifest')).status),200);
      const input=page.locator('input[type=password]');
      await input.fill('invalid');
      await page.getByText('Entrar',{exact:true}).tap();
      await page.getByText('Chave inválida').waitFor();
      assert.equal(await input.inputValue(),'');
      await input.fill(secret);
      await page.getByText('Entrar',{exact:true}).tap();
      await page.getByText('Serviços online').waitFor();
      await page.locator('app-productions').waitFor({state:'attached'});
      for(const section of ['producao','noticias','tabela','fontes']){
        await page.locator('a[href="#'+section+'"]').tap();
        await page.waitForURL('**/#'+section);
        assert(await page.locator('#'+section).evaluate(el=>el.getBoundingClientRect().top>=0));
      }
      assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
      assert(await page.evaluate(()=>[...document.querySelectorAll('button,nav a')].every(el=>el.offsetHeight>=44)));
      await page.getByText('Sair',{exact:true}).tap();
      await input.waitFor();
      assert.equal(await input.inputValue(),'');
      assert.equal(await page.locator('app-sources').count(),0);
      console.log(width,'OK');
      await context.close();
    }
  }finally{await browser.close();}
}
test().catch(error=>{console.error(error.name,error.stack.split('\n').filter(line=>line.includes('mobile.cjs')).join('\n'));process.exitCode=1;});
