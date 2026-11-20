'use strict';
// Epic Launcher-compatible OAuth and free-offer endpoints. Never log tokens or raw responses.
const readline = require('readline');
const emit = x => process.stdout.write(JSON.stringify(x) + '\n');
const account = 'https://account-public-service-prod03.ol.epicgames.com';
const client = '34a02cf8f4414e29b15921876da36f9a';
const clientSecret = 'daafbccc737745039dffe53d94fc76cf';
const auth = 'Basic ' + Buffer.from(client + ':' + clientSecret).toString('base64');
const ua = 'UELauncher/18.0.0';
async function request(url, options = {}) {
  const res = await fetch(url, {...options, signal: AbortSignal.timeout(25000)});
  if (!res.ok) { const err = new Error('http'); err.status = res.status; throw err; }
  return res.json();
}
async function oauth(fields) {
  return request(account + '/account/api/oauth/token', {method:'POST', headers:{Authorization:auth, 'Content-Type':'application/x-www-form-urlencoded','User-Agent':ua}, body:new URLSearchParams({...fields,token_type:'eg1'})});
}
async function entitlements(s) {
  let out = [];
  for (let start = 0; start < 100000; start += 1000) {
    let data = await request('https://entitlement-public-service-prod08.ol.epicgames.com/entitlement/api/account/' + encodeURIComponent(s.account_id) + '/entitlements?start=' + start + '&count=1000', {headers:{Authorization:'bearer '+s.access_token,'User-Agent':ua}});
    if (!Array.isArray(data)) throw new Error('bad entitlement response');
    out.push(...data); if (data.length < 1000) return out;
  }
  throw new Error('too many entitlements');
}
function owned(offer, grants) {
  const ids = new Set((offer.items || []).map(x => x.id).filter(Boolean));
  if (offer.id) ids.add(offer.id);
  return grants.some(x => x.namespace === offer.namespace && ids.has(x.catalogItemId) && x.status !== 'REVOKED');
}
function freeOffers(data, now = Date.now()) {
  const elements = data?.data?.Catalog?.searchStore?.elements;
  if (!Array.isArray(elements)) throw new Error('bad catalog response');
  return elements.filter(e => {
    const price = e?.price?.totalPrice;
    const active = (e?.promotions?.promotionalOffers || []).some(g => (g.promotionalOffers || []).some(p => Date.parse(p.startDate) <= now && now < Date.parse(p.endDate) && p?.discountSetting?.discountPercentage === 0));
    return active && price?.discountPrice === 0 && price?.originalPrice > 0 && e.id && e.namespace && Array.isArray(e.items) && e.items.length > 0;
  });
}
const rl = readline.createInterface({input:process.stdin});
rl.once('line', async line => {
  rl.close();
  try {
    const input = JSON.parse(line);
    if (input.proxy) { const {ProxyAgent, setGlobalDispatcher} = require('undici'); setGlobalDispatcher(new ProxyAgent(input.proxy)); }
    if (input.mode === 'login') {
      let code = input.code.trim();
      if (code.startsWith('{')) code = JSON.parse(code).authorizationCode || '';
      if (!/^[A-Za-z0-9_-]{10,200}$/.test(code)) throw new Error('bad code');
      const s = await oauth({grant_type:'authorization_code',code});
      if (!s.refresh_token || !s.account_id) throw new Error('bad login response');
      emit({type:'session',value:JSON.stringify({refresh_token:s.refresh_token,account_id:s.account_id})});
      emit({type:'done'}); return;
    }
    if (input.mode !== 'check') throw new Error('bad mode');
    const saved = JSON.parse(input.token);
    const s = await oauth({grant_type:'refresh_token',refresh_token:saved.refresh_token});
    if (!s.refresh_token || !s.account_id || s.account_id !== saved.account_id) throw new Error('bad refresh response');
    emit({type:'session',value:JSON.stringify({refresh_token:s.refresh_token,account_id:s.account_id})});
    const profile = await request(account + '/account/api/public/account/' + encodeURIComponent(s.account_id), {headers:{Authorization:'bearer '+s.access_token,'User-Agent':ua}});
    const country = s.country || profile.country;
    if (!/^[A-Z]{2}$/.test(country || '')) { emit({type:'log',message:'Epic 无法确认账号地区，未自动下单，请打开 Epic 商店领取'}); emit({type:'done'}); return; }
    const catalog = await request('https://store-site-backend-static.ak.epicgames.com/freeGamesPromotions?locale=zh-CN&country='+country+'&allowCountries='+country);
    const offers = freeOffers(catalog); let grants = await entitlements(s);
    for (const e of offers) {
      if (owned(e,grants)) { emit({type:'log',message:'Epic 已拥有：'+e.title}); continue; }
      emit({type:'log',message:'Epic 限免待领取：'+e.title+'，请打开 Epic 免费游戏页面领取'});
    }
    if (!offers.length) emit({type:'log',message:'Epic 当前未发现符合条件的限时免费游戏'});
    emit({type:'done'});
  } catch (err) { emit({type:'error',message:'Epic 登录或访问失败，请检查网络或重新授权',status:err.status || undefined}); process.exitCode=1; }
});
