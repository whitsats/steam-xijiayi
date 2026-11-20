'use strict';
const { LoginSession, EAuthTokenPlatformType, EAuthSessionGuardType } = require('steam-session');
const QRCode = require('qrcode');
const readline = require('readline');
const emit = obj => process.stdout.write(JSON.stringify(obj) + '\n');
const rl = readline.createInterface({input: process.stdin, crlfDelay: Infinity});
let session, started = false;
rl.on('line', async line => {
  try {
    const input = JSON.parse(line);
    if (started) {
      if (input.mode !== 'guard' || !session) return;
      try { await session.submitSteamGuardCode(String(input.code || '').trim()); emit({type:'guard_submitted'}); }
      catch (_) { emit({type:'guard_error', message:'验证码不正确或已过期，请重试'}); }
      return;
    }
    started = true;
    const options = input.proxy ? {httpProxy: input.proxy} : {};
    const platform = input.platform === 'web' || input.mode === 'password' ? 'web' : 'mobile';
    session = new LoginSession(platform === 'web' ? EAuthTokenPlatformType.WebBrowser : EAuthTokenPlatformType.MobileApp, options);
    if (input.mode === 'refresh') {
      session.refreshToken = input.token;
      const cookies = await session.getWebCookies();
      const cookie = platform === 'web'
        ? cookies.find(c => c.startsWith('steamLoginSecure=') && /domain=\.?store\.steampowered\.com(?:;|$)/i.test(c)) || cookies.find(c => c.startsWith('steamLoginSecure=') && /domain=\.steampowered\.com(?:;|$)/i.test(c))
        : cookies.find(c => c.startsWith('steamLoginSecure='));
      if (!cookie) throw new Error('missing store cookie');
      emit({type: 'cookie', value: cookie.split(';')[0].slice('steamLoginSecure='.length)});
      process.exit(0);
    }
    if (input.mode !== 'login' && input.mode !== 'password') throw new Error('invalid mode');
    session.loginTimeout = 180000;
    session.on('remoteInteraction', () => emit({type:'scanned'}));
    session.on('authenticated', () => { emit({type:'authenticated', token:session.refreshToken, platform}); process.exit(0); });
    session.on('timeout', () => { emit({type:'error', message:'登录验证已超时，请重新尝试'}); process.exit(1); });
    session.on('error', () => { emit({type:'error', message:'Steam 登录失败，请检查网络后重试'}); process.exit(1); });
    if (input.mode === 'login') {
      const start = await session.startWithQR();
      emit({type:'qr', image:(await QRCode.toDataURL(start.qrChallengeUrl,{width:300,margin:2})).split(',')[1]});
    } else {
      const start = await session.startWithCredentials({accountName:input.account, password:input.password});
      input.password = '';
      if (start.actionRequired) {
        const types = start.validActions.map(x => x.type);
        const code = types.includes(EAuthSessionGuardType.EmailCode) || types.includes(EAuthSessionGuardType.DeviceCode);
        const email = types.includes(EAuthSessionGuardType.EmailCode) || types.includes(EAuthSessionGuardType.EmailConfirmation);
        emit({type:'guard', code, message:email ? '请查看 Steam 发来的邮件，并输入验证码或按邮件提示确认。' : 'Steam 要求额外身份验证；若需要手机确认，请使用 Steam 提供的账户恢复方式。'});
      } else emit({type:'waiting'});
    }
  } catch (error) {
    emit({type:'error', message:error && (error.eresult === 5 || error.eresult === 85) ? 'Steam 账号或密码不正确，请检查后重试' : 'Steam 登录或刷新失败，请检查网络、代理和账号验证', category:error && error.name});
    process.exit(1);
  }
});
