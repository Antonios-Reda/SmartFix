// Live SignalR check: technician posts a message via REST -> customer receives it over /hubs/chat;
// technician sends GPS via hub UpdateLocation -> customer receives LocationUpdated over /hubs/tracking.
// Run from the repository root with the frontend dependencies installed:
//   node backend/tests/e2e/signalr_smoke.mjs [--base http://localhost:5000]
// Dependencies (@microsoft/signalr, ws) are resolved from frontend/node_modules.
import { createRequire } from 'node:module';
import { deflateSync } from 'node:zlib';
const require = createRequire(new URL('../../../frontend/package.json', import.meta.url));
const signalR = require('@microsoft/signalr');
const WebSocket = require('ws');
const baseArg = process.argv.indexOf('--base');
const BASE = baseArg > -1 ? process.argv[baseArg + 1] : 'http://localhost:5000';
const results = [];
const check = (name, ok, info = '') => { results.push(ok); console.log(`${ok ? 'PASS' : 'FAIL'} ${name}${ok ? '' : ' -- ' + info}`); };

class Actor {
  constructor() { this.cookies = {}; }
  cookieHeader() { return Object.entries(this.cookies).map(([k, v]) => `${k}=${v}`).join('; '); }
  async call(method, path, body, extraHeaders = {}) {
    const headers = { Cookie: this.cookieHeader(), ...extraHeaders };
    if (this.cookies['XSRF-TOKEN']) headers['X-CSRF-Token'] = this.cookies['XSRF-TOKEN'];
    let payload;
    if (body instanceof FormData) payload = body; else if (body !== undefined) { headers['Content-Type'] = 'application/json'; payload = JSON.stringify(body); }
    const res = await fetch(BASE + path, { method, headers, body: payload, redirect: 'manual' });
    for (const sc of res.headers.getSetCookie?.() ?? []) { const [kv, ...attrs] = sc.split(';'); const [k, v] = kv.split('='); if (attrs.some(a => a.trim().toLowerCase().startsWith('max-age=0')) || attrs.some(a => a.trim().toLowerCase().startsWith('expires=thu, 01 jan 1970'))) delete this.cookies[k.trim()]; else this.cookies[k.trim()] = v; }
    let data = null; const text = await res.text(); try { data = text ? JSON.parse(text) : null; } catch { data = text; }
    return { status: res.status, data };
  }
  async login(email, password, role) { await this.call('GET', '/api/auth/csrf'); const r = await this.call('POST', '/api/auth/login', { email, password, role }); if (r.status !== 200) throw new Error('login failed ' + r.status + JSON.stringify(r.data)); }
}

// Minimal valid 32x32 RGB PNG built in-process (the upload validator decodes it, so it must be real).
const crcTable = Array.from({ length: 256 }, (_, n) => { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; return c >>> 0; });
const crc32 = (buf) => { let c = 0xffffffff; for (const b of buf) c = crcTable[(c ^ b) & 0xff] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; };
const chunk = (type, data) => { const len = Buffer.alloc(4); len.writeUInt32BE(data.length); const td = Buffer.concat([Buffer.from(type, 'ascii'), data]); const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td)); return Buffer.concat([len, td, crc]); };
const png = () => {
  const w = 32, h = 32, ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 2; ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;
  const raw = Buffer.alloc((w * 3 + 1) * h); for (let y = 0; y < h; y++) { raw[y * (w * 3 + 1)] = 0; for (let x = 0; x < w; x++) { const o = y * (w * 3 + 1) + 1 + x * 3; raw[o] = 15; raw[o + 1] = 76; raw[o + 2] = 92; } }
  const file = Buffer.concat([Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]), chunk('IHDR', ihdr), chunk('IDAT', deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]);
  return new Blob([file], { type: 'image/png' });
};

const cust = new Actor(); const tech = new Actor();
await cust.login('customer@smartfix.test', 'Customer-Pass-12345', 'Customer');
await tech.login('tech@smartfix.test', 'Technician-Pass-12345', 'Technician');

// Create a request + booking the technician accepts
const cat = (await cust.call('GET', '/api/catalog/services')).data;
const svc = cat[0].services[0];
const gov = (await cust.call('GET', '/api/catalog/governorates')).data.find(g => g.nameEn === 'Cairo');
const areas = (await cust.call('GET', `/api/catalog/governorates/${gov.id}/areas`)).data;
// Appointment: a server-published Cairo slot (slot-aligned, inside business hours) a few days ahead; the Cairo→UTC
// offset is derived from the server's nowLocal/nowUtc pair so the script works in both winter and DST periods.
const sched = (await cust.call('GET', '/api/catalog/schedule')).data;
const offsetMs = Date.parse(sched.nowLocal + 'Z') - Date.parse(sched.nowUtc);
const slotLocal = new Date(Date.parse(sched.nextAvailableSlot + 'Z') + (3 + Math.floor(Math.random() * 40)) * 86400000);
slotLocal.setUTCHours(8 + Math.floor(Math.random() * 14), [0, 15, 30, 45][Math.floor(Math.random() * 4)], 0, 0);
const preferredDate = new Date(slotLocal.getTime() - offsetMs).toISOString();
const fd = new FormData();
fd.append('ServiceId', String(svc.id)); fd.append('Description', 'SignalR live check - leaking kitchen tap'); fd.append('GovernorateId', String(gov.id)); fd.append('AreaId', String(areas[0].id));
fd.append('Address', '12 Test St'); fd.append('Latitude', '30.0444'); fd.append('Longitude', '31.2357'); fd.append('PreferredDate', preferredDate); fd.append('IsUrgent', 'false'); fd.append('Quantity', '1');
fd.append('Images', png(), 'a.png');
const req = await cust.call('POST', '/api/requests', fd, { 'Idempotency-Key': crypto.randomUUID() });
check('request created', req.status === 201 || req.status === 200, JSON.stringify(req.data).slice(0, 200));
const sug = await cust.call('GET', `/api/requests/${req.data.id}/suggestions`);
const techMe = (await tech.call('GET', '/api/technicians/me')).data;
const target = (sug.data.items ?? sug.data).find(s => s.id === techMe.id) ?? (sug.data.items ?? sug.data)[0];
const bk = await cust.call('POST', '/api/bookings', { serviceRequestId: req.data.id, technicianId: target.id }, { 'Idempotency-Key': crypto.randomUUID() });
check('booking created', bk.status === 201 || bk.status === 200, JSON.stringify(bk.data).slice(0, 200));
const bookingId = bk.data.id;
const acc = await tech.call('POST', `/api/bookings/${bookingId}/accept`);
check('technician accepted', acc.status === 200, JSON.stringify(acc.data).slice(0, 200));

// --- Chat hub: customer listens, technician sends via hub method; also REST->hub fan-out
const wsFactory = (actor) => class extends WebSocket { constructor(url, protocols, options) { super(url, protocols, { ...(options ?? {}), headers: { Cookie: actor.cookieHeader() } }); } };
const mkHub = (actor, path) => new signalR.HubConnectionBuilder().withUrl(BASE + path, { transport: signalR.HttpTransportType.WebSockets, skipNegotiation: true, WebSocket: wsFactory(actor) }).configureLogging(signalR.LogLevel.Error).build();

const anon = new signalR.HubConnectionBuilder().withUrl(BASE + '/hubs/chat', { transport: signalR.HttpTransportType.WebSockets, skipNegotiation: true, WebSocket }).configureLogging(signalR.LogLevel.None).build();
let anonErr = null; try { await anon.start(); } catch (e) { anonErr = e; }
check('anonymous hub connection rejected', anonErr !== null && anon.state !== signalR.HubConnectionState.Connected, String(anonErr));

const custChat = mkHub(cust, '/hubs/chat'); const techChat = mkHub(tech, '/hubs/chat');
const received = []; custChat.on('ReceiveMessage', m => { received.push(m); });
await custChat.start(); await techChat.start();
check('authenticated hub connections established', custChat.state === 'Connected' && techChat.state === 'Connected');
await custChat.invoke('JoinBooking', bookingId); await techChat.invoke('JoinBooking', bookingId);
const sent = await techChat.invoke('SendMessage', bookingId, 'On my way, 15 minutes');
check('hub SendMessage returns persisted message', sent && sent.id > 0 && sent.content === 'On my way, 15 minutes', JSON.stringify(sent));
await new Promise(r => setTimeout(r, 400));
check('customer received ReceiveMessage in real time', received.some(m => m.id === sent.id), JSON.stringify(received));
const rest = await tech.call('POST', `/api/bookings/${bookingId}/messages`, { content: 'Sent via REST' });
await new Promise(r => setTimeout(r, 400));
check('REST-posted message fans out over the hub', rest.status === 200 || rest.status === 201, JSON.stringify(rest.data).slice(0, 120));
check('…and was received by the customer', received.some(m => m.content === 'Sent via REST'), JSON.stringify(received.map(m => m.content)));
const hist = await cust.call('GET', `/api/bookings/${bookingId}/messages`);
check('messages persisted (history has both)', hist.status === 200 && (hist.data.items ?? hist.data).length >= 2, JSON.stringify(hist.data).slice(0, 160));
let joinErr = null;
// IDOR: a technician who is not a party cannot join the booking room
const reg = new Actor(); await reg.call('GET', '/api/auth/csrf');
const email = `sig${Date.now()}@example.com`;
const r2 = await reg.call('POST', '/api/auth/register/technician', { fullName: 'Other Tech', nickname: 'Other', email, password: 'Other-Pass-12345', phone: '+201000000099', preferredLanguage: 'en', bio: 'x', yearsOfExperience: 2, skillCategoryIds: [cat[0].category.id], areaIds: [areas[0].id] });
check('second technician registered', r2.status === 200 || r2.status === 201, JSON.stringify(r2.data).slice(0, 160));
const otherChat = mkHub(reg, '/hubs/chat'); await otherChat.start();
try { await otherChat.invoke('JoinBooking', bookingId); } catch (e) { joinErr = e; }
check('non-party technician cannot join the booking chat room (object-level authz)', joinErr !== null, String(joinErr));
let sendErr = null; try { await otherChat.invoke('SendMessage', bookingId, 'intruder'); } catch (e) { sendErr = e; }
check('non-party technician cannot send into the booking', sendErr !== null, String(sendErr));
await otherChat.stop();

// --- Tracking hub
const custTrack = mkHub(cust, '/hubs/tracking'); const techTrack = mkHub(tech, '/hubs/tracking');
const locs = []; custTrack.on('LocationUpdated', u => { locs.push(u); });
await custTrack.start(); await techTrack.start();
await custTrack.invoke('JoinTracking', bookingId);
let early = null; try { await techTrack.invoke('UpdateLocation', bookingId, 30.05, 31.23, 12); } catch (e) { early = e; }
check('UpdateLocation rejected before ON_THE_WAY', early !== null, String(early));
const otw = await tech.call('POST', `/api/bookings/${bookingId}/status`, { status: 'ON_THE_WAY' });
check('ON_THE_WAY transition', otw.status === 200, JSON.stringify(otw.data).slice(0, 120));
const consent = await tech.call('POST', `/api/bookings/${bookingId}/tracking-consent`, { enabled: true });
check('tracking consent recorded', consent.status === 200 || consent.status === 204, JSON.stringify(consent.data).slice(0, 120));
const upd = await techTrack.invoke('UpdateLocation', bookingId, 30.05, 31.23, 12);
check('hub UpdateLocation accepted & echoes the stored point', upd && upd.bookingId === bookingId && Math.abs(upd.latitude - 30.05) < 1e-6 && upd.recordedAt, JSON.stringify(upd));
await new Promise(r => setTimeout(r, 400));
check('customer received LocationUpdated in real time', locs.length >= 1 && Math.abs(locs[0].latitude - 30.05) < 1e-6, JSON.stringify(locs));
let badErr = null; try { await techTrack.invoke('UpdateLocation', bookingId, 95, 31.23, 12); } catch (e) { badErr = e; }
check('invalid coordinates rejected by the hub', badErr !== null, String(badErr));
let custErr = null; try { await custTrack.invoke('UpdateLocation', bookingId, 30.05, 31.23, 12); } catch (e) { custErr = e; }
check('customer cannot push technician locations', custErr !== null, String(custErr));
const snap = await cust.call('GET', `/api/bookings/${bookingId}/tracking`);
check('tracking snapshot persisted in LOCATION_LOGS with distance + ETA estimate', snap.status === 200 && snap.data.lastLocation && Math.abs(snap.data.lastLocation.latitude - 30.05) < 1e-6 && typeof snap.data.distanceKm === 'number' && typeof snap.data.etaMinutes === 'number', JSON.stringify(snap.data).slice(0, 200));

// --- Notifications hub: customer should get NotificationReceived when technician posts a message/changes status
const custNotif = mkHub(cust, '/hubs/notifications'); const notifs = []; custNotif.on('NotificationReceived', n => { notifs.push(n); }); const bookingEvents = []; custNotif.on('BookingUpdated', e => { bookingEvents.push(e); });
await custNotif.start();
await tech.call('POST', `/api/bookings/${bookingId}/status`, { status: 'ARRIVED' });
await new Promise(r => setTimeout(r, 500));
check('customer received BookingUpdated/NotificationReceived push on status change', bookingEvents.length + notifs.length >= 1, JSON.stringify({ bookingEvents, notifs }).slice(0, 200));
const list = await cust.call('GET', '/api/notifications?page=1&pageSize=5');
check('notification persisted', list.status === 200 && (list.data.items ?? list.data).length >= 1, JSON.stringify(list.data).slice(0, 160));

for (const h of [custChat, techChat, custTrack, techTrack, custNotif]) await h.stop();
console.log(`\n${results.filter(Boolean).length}/${results.length} SignalR checks passed`);
process.exit(results.every(Boolean) ? 0 : 1);
