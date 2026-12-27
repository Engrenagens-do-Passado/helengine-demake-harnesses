const {chromium}=require(process.env.TEMP+'/node_modules/playwright');
const fs=require('fs');
(async()=>{
const browser=await chromium.launch({channel:'chrome',args:['--disable-gpu']});
try{
 const p=await browser.newPage({viewport:{width:1280,height:720}});
 await p.goto('http://127.0.0.1:8798/');
 await p.waitForFunction(()=>!!plan&&active.readyState>=3);
 const button=await p.locator('#sound').isVisible();
 console.log('Muted autoplay prompt',button);
 if(button){await p.locator('#sound').click();console.log('After click',await p.evaluate(()=>[active.muted,standby.muted,standby.paused,document.querySelector('#sound').hidden]))}
 const html=await p.evaluate(()=>{
    const copy=document.documentElement.cloneNode(true);
    copy.querySelector('meta[http-equiv]').remove();
    copy.querySelector('script').remove();
    copy.querySelectorAll('video').forEach(el=>el.removeAttribute('src'));
    copy.querySelector('#sound').hidden=false;
    return '<!doctype html>'+copy.outerHTML;
 });
 fs.writeFileSync(process.env.TEMP+'/index.html',html);
}finally{await browser.close()}
})()