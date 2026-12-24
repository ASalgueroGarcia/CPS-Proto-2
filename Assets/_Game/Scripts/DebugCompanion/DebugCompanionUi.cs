#if UNITY_EDITOR || DEVELOPMENT_BUILD
/// <summary>
/// Self-contained HTML/CSS/JS single-page app served by <see cref="DebugCompanionServer"/>.
/// Styled in Spectracle's UI palette: curtain red #B8171C, maroon #70080D, cream #F0E2C6,
/// gold #C79B45, and ink #3A2A1E.
/// </summary>
public static class DebugCompanionUi
{
    public const string Html = @"<!DOCTYPE html>
<html lang=""en"">
<head>
<meta charset=""utf-8"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1"">
<title>Spectracle — Debug Companion</title>
<style>
:root {
  --red: #B8171C;
  --maroon: #70080D;
  --cream: #F0E2C6;
  --paper: #FAF3E3;
  --gold: #C79B45;
  --border: #D8C49C;
  --border-strong: #C9B07C;
  --btn: #EADBB8;
  --btn-hover: #F5E6BF;
  --active-row: #F6D9A0;
  --ink: #3A2A1E;
  --muted: #7A6650;
  --input: #FFFDF6;
  --hp: #D98A5B;
}
* { box-sizing: border-box; }
html, body {
  margin: 0; padding: 0; min-height: 100%;
  background: var(--cream); color: var(--ink);
  font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
  font-size: 13px;
}
h1, h2, .serif { font-family: Georgia, 'Times New Roman', serif; font-weight: 500; }

/* Header & Time Bar */
header {
  position: sticky; top: 0; z-index: 20;
  background: var(--red); border-bottom: 3px solid var(--gold);
  padding: 8px 12px; display: flex; flex-wrap: wrap;
  align-items: center; justify-content: space-between; gap: 8px;
}
.brand { display: flex; align-items: center; gap: 10px; }
.brand h1 { margin: 0; font-size: 22px; color: var(--cream); letter-spacing: 0.3px; }
.pill {
  font-size: 11px; padding: 2px 8px; border-radius: 999px;
  background: var(--maroon); color: var(--cream); border: 1px solid rgba(240,226,198,0.35);
}
.pill.ok { background: #2D6A3E; border-color: #6DBB82; }
.pill.err { background: #4B0A0D; border-color: var(--gold); color: var(--gold); }

.time-bar { display: flex; flex-wrap: wrap; align-items: center; gap: 4px; }
.time-bar button {
  background: var(--maroon); border: 1px solid var(--maroon); color: var(--cream);
  border-radius: 3px; padding: 4px 8px; font-size: 12px; cursor: pointer;
}
.time-bar button:hover { border-color: var(--gold); }
.time-bar button.on { background: var(--gold); border-color: var(--gold); color: var(--ink); font-weight: 600; }

/* Tabs */
nav {
  display: flex; flex-wrap: wrap; align-items: center; gap: 6px;
  padding: 8px 12px 0; background: var(--cream);
  border-bottom: 1px solid var(--border);
}
nav button {
  background: var(--btn); border: 1px solid var(--border-strong); border-bottom: none;
  border-radius: 5px 5px 0 0; padding: 6px 14px; color: var(--ink);
  cursor: pointer; font-size: 13px; font-weight: 600;
}
nav button:hover { background: var(--btn-hover); }
nav button.on { background: var(--paper); color: var(--red); border-color: var(--border); position: relative; top: 1px; }
nav .spacer { flex: 1; }
nav .scene-tag { font-size: 12px; color: var(--muted); padding-bottom: 6px; }

.notice {
  background: var(--gold); color: var(--ink);
  padding: 7px 12px; font-size: 13px; display: none;
}
.notice.show { display: block; }

main { padding: 10px 12px 24px; max-width: 1120px; margin: 0 auto; }
main.all-grid { max-width: 1600px; display: grid; grid-template-columns: repeat(auto-fit, minmax(430px, 1fr)); gap: 12px; }
.tab-pane { display: none; }
.tab-pane.active, main.all-grid .tab-pane { display: block; }

/* Cards & Controls */
.card {
  background: var(--paper); border: 1px solid var(--border); border-radius: 5px;
  padding: 10px; margin-bottom: 10px;
}
.card h2 { margin: 0 0 8px; font-size: 17px; color: var(--maroon); }
.muted { color: var(--muted); font-size: 12px; }
.row { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; margin-bottom: 6px; }
.row:last-child { margin-bottom: 0; }
.grow { flex: 1 1 120px; min-width: 0; }

button.ui {
  background: var(--btn); border: 1px solid var(--border-strong); border-radius: 3px;
  color: var(--ink); padding: 5px 10px; font-size: 12.5px; cursor: pointer;
}
button.ui:hover:not(:disabled) { background: var(--btn-hover); border-color: var(--gold); }
button.ui.primary, button.ui.on { background: var(--red); border-color: var(--maroon); color: var(--paper); }
button.ui.primary:hover:not(:disabled), button.ui.on:hover:not(:disabled) { background: var(--maroon); }
button.ui:disabled { opacity: 0.45; cursor: not-allowed; }

input[type=text], input[type=number], select {
  background: var(--input); border: 1px solid var(--border-strong); border-radius: 3px;
  color: var(--ink); padding: 4px 7px; font-size: 12.5px;
}
input:focus, select:focus { outline: none; border-color: var(--red); }
input[type=range] { accent-color: var(--red); cursor: pointer; }
label.chk { display: inline-flex; align-items: center; gap: 5px; cursor: pointer; user-select: none; margin-right: 8px; }
label.chk input { accent-color: var(--red); width: 15px; height: 15px; }

/* Items */
.item-list {
  max-height: 340px; overflow-y: auto; border: 1px solid var(--border);
  border-radius: 4px; background: var(--paper); margin-bottom: 10px;
}
.item-row {
  display: flex; align-items: center; gap: 8px; padding: 6px 8px;
  border-bottom: 1px solid #E3D3AE;
}
.item-row:last-child { border-bottom: none; }
.item-row:hover { background: var(--btn-hover); }
.item-row.on { background: var(--active-row); }
.item-icon {
  width: 34px; height: 34px; flex-shrink: 0; border-radius: 4px;
  background: var(--cream); border: 1px solid var(--border);
  display: flex; align-items: center; justify-content: center;
  font-weight: 700; color: var(--maroon); overflow: hidden;
}
.item-icon img { width: 100%; height: 100%; object-fit: contain; }
.item-info { flex: 1; min-width: 0; }
.item-name { font-weight: 700; font-size: 13px; }
.item-eff { font-size: 11.5px; color: var(--muted); word-break: break-word; }
.item-price { width: 32px; text-align: right; flex-shrink: 0; font-variant-numeric: tabular-nums; }
.switch { width: 46px; flex-shrink: 0; text-align: center; }

.stat-grid { display: grid; grid-template-columns: 1fr auto auto; gap: 3px 14px; font-variant-numeric: tabular-nums; }
.stat-base { text-align: right; color: var(--muted); }
.stat-now { text-align: right; font-weight: 700; }
.stat-now.changed { color: var(--red); }

/* Enemies */
.prefab-grid { display: flex; flex-wrap: wrap; gap: 6px; margin-bottom: 8px; }
.enemy-card {
  min-width: 96px; padding: 8px 10px; text-align: center;
  border-radius: 4px; font-weight: 600;
}
.enemy-list { max-height: 210px; overflow-y: auto; margin-bottom: 8px; }
.enemy-row {
  display: flex; flex-wrap: wrap; align-items: center; gap: 8px;
  padding: 5px 8px; border-left: 3px solid transparent;
  cursor: pointer; border-bottom: 1px solid #E3D3AE;
}
.enemy-row:hover { background: var(--btn-hover); }
.enemy-row.on { border-left-color: var(--red); background: var(--active-row); }
.enemy-name { font-weight: 600; min-width: 90px; flex: 1; }
.hp-bar {
  position: relative; width: 120px; height: 18px; flex-shrink: 0;
  background: var(--border); border: 1px solid var(--border-strong); border-radius: 3px; overflow: hidden;
}
.hp-fill { height: 100%; background: var(--hp); transition: width 0.1s linear; }
.hp-text {
  position: absolute; inset: 0; display: flex; align-items: center; justify-content: center;
  font-size: 11px; font-weight: 600; color: var(--ink);
}
.enemy-state { min-width: 68px; font-size: 12px; }
.enemy-dps { font-size: 12px; color: var(--muted); font-variant-numeric: tabular-nums; }

/* Fields table */
.fields-grid { display: grid; grid-template-columns: minmax(110px, 1fr) minmax(90px, 150px); gap: 5px 10px; align-items: center; }
.fields-grid .field-label { font-size: 12.5px; }
.fields-grid .field-label.changed { color: var(--red); font-weight: 700; }
.section-sub { font-family: Georgia, serif; font-size: 15px; color: var(--maroon); margin: 10px 0 6px; }

/* Export modal */
dialog {
  background: var(--paper); color: var(--ink); border: 2px solid var(--gold);
  border-radius: 6px; padding: 14px; max-width: 640px; width: 92vw;
}
dialog::backdrop { background: rgba(58, 42, 30, 0.55); }
dialog textarea {
  width: 100%; height: 260px; font-family: Consolas, monospace; font-size: 12px;
  background: var(--input); color: var(--ink); border: 1px solid var(--border-strong);
  border-radius: 4px; padding: 8px;
}
.toast {
  position: fixed; bottom: 14px; right: 14px; z-index: 50;
  background: var(--maroon); color: var(--cream); border: 1px solid var(--gold);
  padding: 7px 12px; border-radius: 4px; font-size: 12.5px; display: none;
}
.toast.show { display: block; }
.pin-overlay {
  position: fixed; inset: 0; z-index: 60;
  background: rgba(58, 42, 30, 0.72);
  display: none; align-items: center; justify-content: center; padding: 16px;
}
.pin-overlay.show { display: flex; }
.pin-card {
  background: var(--paper); border: 2px solid var(--gold); border-radius: 6px;
  padding: 18px; width: 100%; max-width: 340px; text-align: center;
}
.pin-card h2 { margin: 0 0 6px; color: var(--maroon); font-size: 20px; }
.pin-input {
  width: 150px; text-align: center; font-size: 24px; letter-spacing: 6px;
  font-weight: 700; margin: 10px 0;
}
.pin-err { color: var(--red); font-size: 12px; min-height: 16px; margin-bottom: 6px; }
</style>
</head>
<body>
<header>
  <div class=""brand"">
    <h1>Spectracle Debug</h1>
    <span id=""conn"" class=""pill"">Connecting...</span>
  </div>
  <div class=""time-bar"">
    <button id=""btnPause"" title=""Freeze gameplay"">Pause</button>
    <button id=""btnStep"" title=""Advance one frame and pause"">Step</button>
    <button class=""spd"" data-s=""0.1"">x0.1</button>
    <button class=""spd"" data-s=""0.25"">x0.25</button>
    <button class=""spd"" data-s=""0.5"">x0.5</button>
    <button class=""spd"" data-s=""1"">x1</button>
    <button class=""spd"" data-s=""2"">x2</button>
  </div>
</header>

<nav>
  <button class=""tab on"" data-tab=""items"">Items</button>
  <button class=""tab"" data-tab=""enemies"">Enemies</button>
  <button class=""tab"" data-tab=""player"">Player</button>
  <button class=""tab"" data-tab=""rooms"">Rooms</button>
  <button class=""tab"" data-tab=""all"" title=""Show all four panels side by side on wide monitors"">All</button>
  <span class=""spacer""></span>
  <button id=""btnQr"" class=""ui"" style=""margin-bottom:4px"" title=""Show QR code to connect from your phone"">Phone QR</button>
  <span id=""sceneTag"" class=""scene-tag""></span>
</nav>

<div id=""notice"" class=""notice""></div>

<main id=""main"">
  <!-- ITEMS -->
  <section id=""pane-items"" class=""tab-pane active"">
    <div class=""card"">
      <h2>Items</h2>
      <div class=""row"">
        <input id=""itemSearch"" type=""text"" class=""grow"" placeholder=""Search by name or effect..."">
        <span id=""itemCount"" class=""muted"">0/0 active</span>
      </div>
      <div id=""familyBar"" class=""row""></div>
      <div class=""row"">
        <button id=""btnEnableVis"" class=""ui"">Enable visible</button>
        <button id=""btnDisableVis"" class=""ui"">Disable visible</button>
      </div>
      <div id=""itemList"" class=""item-list""></div>
    </div>

    <div class=""card"">
      <h2>Stats: base vs current</h2>
      <div id=""statGrid"" class=""stat-grid""></div>
    </div>

    <div class=""card"">
      <h2>Builds (saved in this browser)</h2>
      <div class=""row"">
        <input id=""buildName"" type=""text"" class=""grow"" placeholder=""Build name..."">
        <button id=""btnSaveBuild"" class=""ui"">Save active</button>
      </div>
      <div id=""buildList"" class=""row""></div>
    </div>
  </section>

  <!-- ENEMIES -->
  <section id=""pane-enemies"" class=""tab-pane"">
    <div class=""card"">
      <h2>Spawn</h2>
      <div id=""prefabGrid"" class=""prefab-grid""></div>
      <div class=""row"">
        <label style=""min-width:92px"">Count: <strong id=""cntVal"">1</strong></label>
        <input id=""spawnCount"" type=""range"" min=""1"" max=""10"" value=""1"" class=""grow"">
      </div>
      <div class=""row"">
        <label style=""min-width:92px"">Distance: <strong id=""distVal"">5</strong> m</label>
        <input id=""spawnDist"" type=""range"" min=""2"" max=""15"" step=""0.5"" value=""5"" class=""grow"">
      </div>
      <div class=""row"">
        <button id=""btnSpawn"" class=""ui primary"">Spawn in front</button>
        <button id=""btnClearTest"" class=""ui"">Clear test enemies</button>
      </div>
      <div id=""enemyNotice"" class=""muted""></div>
    </div>

    <div class=""card"">
      <h2>Behaviour</h2>
      <div class=""row"">
        <button class=""ui emode"" data-m=""Statue"">Statue</button>
        <button class=""ui emode"" data-m=""Anchored"">Anchored</button>
        <button class=""ui emode"" data-m=""Normal"">Normal</button>
      </div>
      <div class=""row"">
        <button class=""ui escope"" data-w=""0"">Test enemies only</button>
        <button class=""ui escope"" data-w=""1"">All in room</button>
      </div>
      <div class=""row"">
        <label class=""chk""><input id=""chkImmortal"" type=""checkbox""> Immortal</label>
        <label class=""chk""><input id=""chkRanges"" type=""checkbox""> Show ranges</label>
      </div>
    </div>

    <div class=""card"">
      <h2>Enemies in room</h2>
      <div id=""enemyList"" class=""enemy-list""></div>
      <div class=""row"">
        <button id=""btnEHeal"" class=""ui"">Heal</button>
        <button id=""btnEKill"" class=""ui"">Kill</button>
        <button id=""btnEMeter"" class=""ui"">Reset meter</button>
        <button id=""btnERespawn"" class=""ui"">Respawn</button>
      </div>
      <div id=""attackBar"" class=""row""></div>
    </div>

    <div class=""card"">
      <div class=""row"" style=""justify-content:space-between"">
        <h2 style=""margin:0"">Tuning (live)</h2>
        <button id=""btnExportEnemy"" class=""ui primary"">Export JSON</button>
      </div>
      <div class=""muted"" style=""margin:4px 0 8px"">Edits apply immediately in RAM. Export JSON to share values back to Unity prefabs.</div>
      <div id=""enemyFields""></div>
    </div>
  </section>

  <!-- PLAYER -->
  <section id=""pane-player"" class=""tab-pane"">
    <div class=""card"">
      <h2>Cheats</h2>
      <div class=""row"">
        <span>Health</span>
        <input id=""hpSlider"" type=""range"" min=""1"" max=""100"" value=""100"" class=""grow"">
        <strong id=""hpLabel"" style=""min-width:74px;text-align:right"">-</strong>
        <button id=""btnPHeal"" class=""ui"">Heal</button>
      </div>
      <div class=""row"">
        <label class=""chk""><input id=""chkInvinc"" type=""checkbox""> Invincible</label>
        <label class=""chk""><input id=""chkNoCd"" type=""checkbox""> No dash / special cooldown</label>
      </div>
      <div class=""row"">
        <button id=""btnButtons"" class=""ui"">+100 buttons</button>
        <button id=""btnTickets"" class=""ui"">+10 tickets</button>
      </div>
      <div id=""moneyInfo"" class=""muted""></div>
    </div>

    <div class=""card"">
      <div class=""row"" style=""justify-content:space-between"">
        <h2 style=""margin:0"">Player tuning (live)</h2>
        <div class=""row"" style=""margin:0"">
          <button id=""btnUndoPlayer"" class=""ui"">Undo all</button>
          <button id=""btnExportPlayer"" class=""ui primary"">Export JSON</button>
        </div>
      </div>
      <div class=""muted"" style=""margin:4px 0 8px"">Active items stay applied on top of your edits and persist across room reloads.</div>
      <div id=""playerAssets""></div>
    </div>
  </section>

  <!-- ROOMS -->
  <section id=""pane-rooms"" class=""tab-pane"">
    <div class=""card"">
      <h2>Map &amp; Session</h2>
      <button id=""btnLoadMap"" class=""ui primary"" style=""width:100%"">Load map scene</button>
    </div>

    <div class=""card"">
      <h2>Room setup</h2>
      <div class=""row"">
        <label style=""min-width:92px"">Map row: <strong id=""rowVal"">1</strong></label>
        <input id=""roomRow"" type=""range"" min=""1"" max=""8"" value=""1"" class=""grow"">
      </div>
      <div class=""row"">
        <label style=""min-width:92px"">Act scene: <strong id=""sceneVal"">1</strong></label>
        <input id=""roomScene"" type=""range"" min=""1"" max=""3"" value=""1"" class=""grow"">
      </div>
      <div class=""row"">
        <label style=""min-width:92px"">Layout</label>
        <select id=""roomLayout"" class=""grow""><option value="""">Random (same as map)</option></select>
        <button id=""btnApplyLayout"" class=""ui primary"">Apply layout</button>
      </div>
    </div>

    <div class=""card"">
      <h2>Jump to room</h2>
      <div class=""row"">
        <button class=""ui primary jump"" data-r=""Empty"">Empty test room</button>
      </div>
      <div class=""row"">
        <button class=""ui jump"" data-r=""Combat"">Combat</button>
        <button class=""ui jump"" data-r=""Elite"">Elite</button>
        <button class=""ui jump"" data-r=""Boss"">Boss</button>
        <button class=""ui jump"" data-r=""Shop"">Shop</button>
        <button class=""ui jump"" data-r=""Health"">Health</button>
        <button class=""ui jump"" data-r=""Treasure"">Treasure</button>
      </div>
      <div class=""row"">
        <button class=""ui jump"" data-r=""Mystery"">Mystery</button>
        <button class=""ui jump"" data-r=""Rest"">Rest</button>
        <button class=""ui jump"" data-r=""Deal"">Deal</button>
        <button class=""ui jump"" data-r=""Narrative"">Narrative</button>
      </div>
    </div>

    <div class=""card"">
      <h2>Current room</h2>
      <div class=""row"">
        <button id=""btnKillWave"" class=""ui"">Kill wave</button>
        <button id=""btnBackMap"" class=""ui"">Back to map</button>
      </div>
    </div>
  </section>
</main>

<dialog id=""exportDlg"">
  <h2 id=""exportTitle"" class=""serif"" style=""margin:0 0 8px;color:var(--maroon)"">Exported tuning</h2>
  <textarea id=""exportText"" readonly></textarea>
  <div class=""row"" style=""justify-content:flex-end;margin-top:8px"">
    <button id=""btnCopyExport"" class=""ui primary"">Copy JSON</button>
    <button id=""btnCloseExport"" class=""ui"">Close</button>
  </div>
</dialog>

<dialog id=""qrDlg"" style=""max-width:340px;text-align:center"">
  <h2 class=""serif"" style=""margin:0 0 8px;color:var(--maroon)"">Connect from phone</h2>
  <img id=""qrImg"" alt=""QR code"" style=""width:220px;height:220px;image-rendering:pixelated;border:1px solid var(--border);border-radius:4px"">
  <div id=""qrInfo"" class=""muted"" style=""margin-top:8px;word-break:break-all""></div>
  <div class=""row"" style=""justify-content:center;margin-top:10px"">
    <button id=""btnCloseQr"" class=""ui primary"">Close</button>
  </div>
</dialog>
<div id=""toast"" class=""toast""></div>

<div id=""pinOverlay"" class=""pin-overlay"">
  <div class=""pin-card"">
    <h2 class=""serif"">Enter 4-digit PIN</h2>
    <div class=""muted"">Check the top banner in the game on your PC (<strong>F11</strong> toggles banner, <strong>F12</strong> toggles server).</div>
    <input id=""pinInput"" class=""pin-input"" type=""text"" inputmode=""numeric"" maxlength=""4"" autocomplete=""off"" placeholder=""0000"">
    <div id=""pinErr"" class=""pin-err""></div>
    <button id=""btnUnlock"" class=""ui primary"" style=""width:100%"">Unlock</button>
  </div>
</div>

<script>
const FAMILIES = ['All', 'Attack', 'Special', 'Dash', 'Health', 'Enemies', 'Other'];
const BUILDS_KEY = 'spectracle.debug.builds.v1';
const PIN_KEY = 'spectracle.debug.pin.v1';

let state = null;
let activeTab = 'items';
let activeFamily = 'All';
let pickedPrefab = null;
let lastLayoutsKey = '';
let lastEnemyFieldsKey = '';
let lastPlayerAssetsKey = '';
let busy = false;
let sessionPin = new URLSearchParams(location.search).get('pin') || sessionStorage.getItem(PIN_KEY) || '';
let pinLocked = false;

const $ = id => document.getElementById(id);

function authHeaders(extra) {
  const h = Object.assign({}, extra || {});
  if (sessionPin) h['X-Debug-Pin'] = sessionPin;
  return h;
}

function showPinPrompt(msg) {
  pinLocked = true;
  $('pinErr').textContent = msg || '';
  const ov = $('pinOverlay');
  if (!ov.classList.contains('show')) {
    ov.classList.add('show');
    $('pinInput').focus();
  }
}

function hidePinPrompt() {
  pinLocked = false;
  $('pinOverlay').classList.remove('show');
  $('pinErr').textContent = '';
}

async function submitPin() {
  const v = $('pinInput').value.trim();
  if (v.length !== 4) { $('pinErr').textContent = 'Enter the 4-digit PIN.'; return; }
  sessionPin = v;
  sessionStorage.setItem(PIN_KEY, v);
  pinLocked = false;
  await poll(true);
}
$('btnUnlock').onclick = submitPin;
$('pinInput').onkeydown = e => { if (e.key === 'Enter') submitPin(); };

function showToast(msg) {
  const el = $('toast');
  el.textContent = msg;
  el.classList.add('show');
  clearTimeout(showToast._t);
  showToast._t = setTimeout(() => el.classList.remove('show'), 2200);
}

async function act(payload) {
  try {
    const res = await fetch('/api/action', {
      method: 'POST',
      headers: authHeaders({ 'Content-Type': 'application/json' }),
      body: JSON.stringify(payload)
    });
    if (res.status === 401) { showPinPrompt('PIN required.'); return null; }
    const data = await res.json();
    if (!data.ok && data.error) showToast('Error: ' + data.error);
    await poll();
    return data;
  } catch {
    setConn(false);
    return null;
  }
}

function setConn(ok) {
  const c = $('conn');
  c.textContent = ok ? 'Connected' : 'Reconnecting...';
  c.className = 'pill ' + (ok ? 'ok' : 'err');
}

// Tabs
document.querySelectorAll('nav button.tab').forEach(btn => {
  btn.onclick = () => {
    activeTab = btn.dataset.tab;
    document.querySelectorAll('nav button.tab').forEach(b => b.classList.toggle('on', b === btn));
    const main = $('main');
    main.classList.toggle('all-grid', activeTab === 'all');
    document.querySelectorAll('.tab-pane').forEach(p => p.classList.toggle('active', p.id === 'pane-' + activeTab));
    renderNotice();
  };
});

// Time bar
$('btnPause').onclick = () => state && act({ type: 'setPaused', flag: !state.paused });
$('btnStep').onclick = () => act({ type: 'stepFrame' });
document.querySelectorAll('.time-bar .spd').forEach(btn => {
  btn.onclick = () => act({ type: 'setSpeed', number: parseFloat(btn.dataset.s) });
});

// Family bar
const familyBar = $('familyBar');
FAMILIES.forEach(f => {
  const b = document.createElement('button');
  b.className = 'ui' + (f === 'All' ? ' on' : '');
  b.textContent = f;
  b.dataset.f = f;
  b.onclick = () => {
    activeFamily = f;
    familyBar.querySelectorAll('button').forEach(x => x.classList.toggle('on', x.dataset.f === f));
    if (state) renderItems();
  };
  familyBar.appendChild(b);
});

$('itemSearch').oninput = () => state && renderItems();
$('btnEnableVis').onclick = () => act({ type: 'setItems', names: visibleItems().map(i => i.id), flag: true });
$('btnDisableVis').onclick = () => act({ type: 'setItems', names: visibleItems().map(i => i.id), flag: false });

// Builds in localStorage
function loadBuilds() {
  try { return JSON.parse(localStorage.getItem(BUILDS_KEY) || '[]'); } catch { return []; }
}
function saveBuilds(list) { localStorage.setItem(BUILDS_KEY, JSON.stringify(list)); }
$('btnSaveBuild').onclick = () => {
  const name = $('buildName').value.trim();
  if (!name || !state) return;
  const active = (state.items || []).filter(i => i.owned).map(i => i.id);
  if (!active.length) return;
  const list = loadBuilds().filter(b => b.name !== name);
  list.push({ name, items: active });
  saveBuilds(list);
  $('buildName').value = '';
  renderBuilds();
  showToast('Saved build: ' + name);
};

// Enemy controls
$('spawnCount').oninput = e => { $('cntVal').textContent = e.target.value; };
$('spawnDist').oninput = e => { $('distVal').textContent = e.target.value; };
$('btnSpawn').onclick = () => pickedPrefab && act({
  type: 'spawnEnemy', name: pickedPrefab,
  count: parseInt($('spawnCount').value, 10),
  number: parseFloat($('spawnDist').value)
});
$('btnClearTest').onclick = () => act({ type: 'clearTestEnemies' });

function pushBehaviour(overrides) {
  if (!state) return;
  act(Object.assign({
    type: 'setEnemyBehaviour',
    mode: state.enemyMode,
    wholeRoom: state.wholeRoom,
    immortal: state.immortal,
    showRanges: state.showRanges
  }, overrides));
}
document.querySelectorAll('.emode').forEach(b => b.onclick = () => pushBehaviour({ mode: b.dataset.m }));
document.querySelectorAll('.escope').forEach(b => b.onclick = () => pushBehaviour({ wholeRoom: b.dataset.w === '1' }));
$('chkImmortal').onchange = e => pushBehaviour({ immortal: e.target.checked });
$('chkRanges').onchange = e => pushBehaviour({ showRanges: e.target.checked });
$('btnEHeal').onclick = () => state && act({ type: 'healEnemy', id: state.focusedEnemyId });
$('btnEKill').onclick = () => state && act({ type: 'killEnemy', id: state.focusedEnemyId });
$('btnEMeter').onclick = () => state && act({ type: 'resetEnemyMeter', id: state.focusedEnemyId });
$('btnERespawn').onclick = () => state && act({ type: 'respawnEnemy', id: state.focusedEnemyId });
$('btnExportEnemy').onclick = async () => {
  if (!state || !state.focusedEnemyId) return;
  const r = await act({ type: 'exportEnemyTuning', id: state.focusedEnemyId });
  if (r && r.payload) openExport('Enemy tuning JSON', r.payload);
};

// Player controls
$('hpSlider').onchange = e => act({ type: 'setPlayerHealth', number: parseFloat(e.target.value) });
$('hpSlider').oninput = e => { if (state) $('hpLabel').textContent = Math.round(e.target.value) + ' / ' + Math.round(state.playerMaxHealth); };
$('btnPHeal').onclick = () => act({ type: 'healPlayer' });
$('chkInvinc').onchange = e => act({ type: 'setInvincible', flag: e.target.checked });
$('chkNoCd').onchange = e => act({ type: 'setNoCooldowns', flag: e.target.checked });
$('btnButtons').onclick = () => act({ type: 'addButtons', count: 100 });
$('btnTickets').onclick = () => act({ type: 'addTickets', count: 10 });
$('btnUndoPlayer').onclick = () => act({ type: 'undoPlayerTuning', asset: '' });
$('btnExportPlayer').onclick = async () => {
  const r = await act({ type: 'exportPlayerTuning' });
  if (r && r.payload) openExport('Player tuning JSON', r.payload);
};

// Rooms controls
$('btnLoadMap').onclick = () => act({ type: 'loadMapScene' });
$('btnApplyLayout').onclick = () => act({
  type: 'applyLayout',
  row: parseInt($('roomRow').value, 10) - 1,
  scene: parseInt($('roomScene').value, 10) - 1,
  layout: $('roomLayout').value
});
$('roomRow').oninput = e => { $('rowVal').textContent = e.target.value; };
$('roomScene').oninput = e => { $('sceneVal').textContent = e.target.value; };
document.querySelectorAll('.jump').forEach(b => {
  b.onclick = () => act({
    type: 'jumpRoom',
    name: b.dataset.r,
    row: parseInt($('roomRow').value, 10) - 1,
    scene: parseInt($('roomScene').value, 10) - 1,
    layout: $('roomLayout').value
  });
});
$('btnKillWave').onclick = () => act({ type: 'killWave' });
$('btnBackMap').onclick = () => act({ type: 'backToMap' });

// Export dialog
function openExport(title, json) {
  $('exportTitle').textContent = title;
  $('exportText').value = json;
  $('exportDlg').showModal();
}
$('btnCloseExport').onclick = () => $('exportDlg').close();
$('btnQr').onclick = () => {
  if (!state) return;
  $('qrImg').src = '/api/qr?t=' + Date.now() + (sessionPin ? '&pin=' + encodeURIComponent(sessionPin) : '');
  $('qrInfo').textContent = (state.lanUrl || '') + (state.pin ? '  ·  PIN: ' + state.pin : '');
  $('qrDlg').showModal();
};
$('btnCloseQr').onclick = () => $('qrDlg').close();
$('btnCopyExport').onclick = async () => {
  const txt = $('exportText').value;
  try { await navigator.clipboard.writeText(txt); showToast('Copied to clipboard'); }
  catch { $('exportText').select(); document.execCommand('copy'); showToast('Copied'); }
};

function visibleItems() {
  if (!state || !state.items) return [];
  const q = $('itemSearch').value.trim().toLowerCase();
  return state.items.filter(it => {
    if (activeFamily !== 'All' && !(it.families || []).includes(activeFamily)) return false;
    if (!q) return true;
    return it.name.toLowerCase().includes(q) || it.effects.toLowerCase().includes(q);
  });
}

function renderNotice() {
  const el = $('notice');
  if (!state) { el.classList.remove('show'); return; }
  let msg = '';
  if (activeTab === 'items' && !state.canChangeItems)
    msg = state.hasPlayer ? 'Items can only be toggled inside a room.' : 'Load the map and enter a room to toggle items.';
  else if (activeTab === 'enemies' && !state.hasPlayer)
    msg = 'No player found: open Rooms and jump into the Empty test room.';
  else if (activeTab === 'player' && !state.hasPlayer)
    msg = 'No player right now. Enter a room to use cheats and live tuning.';
  else if (activeTab === 'rooms' && !state.hasMap)
    msg = 'Current scene has no map. Click ""Load map scene"" to jump between rooms.';
  else if (activeTab === 'rooms' && state.isGamePaused)
    msg = 'Close the shop or pause menu to switch rooms.';

  el.textContent = msg;
  el.classList.toggle('show', msg.length > 0);
}

function renderItems() {
  const items = state.items || [];
  const owned = items.filter(i => i.owned).length;
  $('itemCount').textContent = owned + '/' + items.length + ' active';
  $('btnEnableVis').disabled = !state.canChangeItems;
  $('btnDisableVis').disabled = !state.canChangeItems;
  $('btnSaveBuild').disabled = owned === 0;

  const list = $('itemList');
  const vis = visibleItems();
  const frag = document.createDocumentFragment();
  vis.forEach(it => {
    const row = document.createElement('div');
    row.className = 'item-row' + (it.owned ? ' on' : '');
    row.title = it.description || '';

    const icon = document.createElement('div');
    icon.className = 'item-icon';
    if (it.hasIcon) {
      const img = document.createElement('img');
      img.src = '/api/icon?name=' + encodeURIComponent(it.id) + (sessionPin ? '&pin=' + encodeURIComponent(sessionPin) : '');
      img.onerror = () => { icon.textContent = it.name.slice(0, 2).toUpperCase(); };
      icon.appendChild(img);
    } else {
      icon.textContent = it.name.slice(0, 2).toUpperCase();
    }

    const info = document.createElement('div');
    info.className = 'item-info';
    info.innerHTML = '<div class=""item-name""></div><div class=""item-eff""></div>';
    info.children[0].textContent = it.name;
    info.children[1].textContent = it.effects;

    const price = document.createElement('div');
    price.className = 'item-price';
    price.textContent = it.price;

    const sw = document.createElement('button');
    sw.className = 'ui switch' + (it.owned ? ' on' : '');
    sw.textContent = it.owned ? 'ON' : 'OFF';
    sw.disabled = !state.canChangeItems;
    sw.onclick = () => act({ type: 'toggleItem', name: it.id, flag: !it.owned });

    row.append(icon, info, price, sw);
    frag.appendChild(row);
  });
  list.replaceChildren(frag);

  const sg = $('statGrid');
  const sf = document.createDocumentFragment();
  (state.stats || []).forEach(s => {
    const n = document.createElement('div'); n.textContent = s.name;
    const b = document.createElement('div'); b.className = 'stat-base'; b.textContent = s.baseValue;
    const now = document.createElement('div'); now.className = 'stat-now' + (s.changed ? ' changed' : ''); now.textContent = s.nowValue;
    sf.append(n, b, now);
  });
  sg.replaceChildren(sf);
  renderBuilds();
}

function renderBuilds() {
  const box = $('buildList');
  const builds = loadBuilds();
  if (!builds.length) {
    box.innerHTML = '<span class=""muted"">Enable items, name them, and save to repeat this setup.</span>';
    return;
  }
  const frag = document.createDocumentFragment();
  builds.forEach(b => {
    const apply = document.createElement('button');
    apply.className = 'ui';
    apply.textContent = b.name + ' (' + b.items.length + ')';
    apply.disabled = !state || !state.canChangeItems;
    apply.onclick = () => act({ type: 'applyBuild', names: b.items });

    const del = document.createElement('button');
    del.className = 'ui';
    del.textContent = 'Delete';
    del.onclick = () => { saveBuilds(loadBuilds().filter(x => x.name !== b.name)); renderBuilds(); };
    frag.append(apply, del);
  });
  box.replaceChildren(frag);
}

function renderEnemies() {
  const prefabs = state.enemyPrefabs || [];
  if (!pickedPrefab && prefabs.length) pickedPrefab = prefabs[0].id;
  const pg = $('prefabGrid');
  const pf = document.createDocumentFragment();
  prefabs.forEach(p => {
    const b = document.createElement('button');
    b.className = 'ui enemy-card' + (p.id === pickedPrefab ? ' on' : '');
    b.textContent = p.name;
    b.onclick = () => { pickedPrefab = p.id; renderEnemies(); };
    pf.appendChild(b);
  });
  pg.replaceChildren(pf);

  $('btnSpawn').disabled = !state.hasPlayer || !pickedPrefab;
  $('btnClearTest').disabled = !state.hasPlayer;
  $('enemyNotice').textContent = state.enemyNotice || '';

  document.querySelectorAll('.emode').forEach(b => b.classList.toggle('on', b.dataset.m === state.enemyMode));
  document.querySelectorAll('.escope').forEach(b => b.classList.toggle('on', (b.dataset.w === '1') === state.wholeRoom));
  $('chkImmortal').checked = state.immortal;
  $('chkRanges').checked = state.showRanges;

  const list = $('enemyList');
  const enemies = state.enemies || [];
  const focused = enemies.find(e => e.id === state.focusedEnemyId) || null;
  if (!enemies.length) {
    list.innerHTML = '<div class=""muted"">No enemies in room yet.</div>';
  } else {
    const ef = document.createDocumentFragment();
    enemies.forEach(e => {
      const row = document.createElement('div');
      row.className = 'enemy-row' + (focused && e.id === focused.id ? ' on' : '');
      row.onclick = () => act({ type: 'focusEnemy', id: e.id });

      const pct = e.maxHp > 0 ? Math.max(0, Math.min(100, (e.hp / e.maxHp) * 100)) : 0;
      const dmg = e.hits === 0 ? 'no hits' : e.lastHit.toFixed(1) + ' · total ' + e.totalDamage.toFixed(1) + ' · ' + e.dps.toFixed(1) + '/s';
      row.innerHTML =
        '<div class=""enemy-name""></div>' +
        '<div class=""hp-bar""><div class=""hp-fill"" style=""width:' + pct + '%""></div><div class=""hp-text"">' + Math.round(e.hp) + ' / ' + Math.round(e.maxHp) + '</div></div>' +
        '<div class=""enemy-state""></div><div class=""enemy-dps""></div>';
      row.children[0].textContent = e.name;
      row.children[2].textContent = e.state;
      row.children[3].textContent = dmg;
      ef.appendChild(row);
    });
    list.replaceChildren(ef);
  }

  $('btnEHeal').disabled = !focused;
  $('btnEKill').disabled = !focused;
  $('btnEMeter').disabled = !focused;
  $('btnERespawn').disabled = !focused || !focused.isTestEnemy;
  $('btnExportEnemy').disabled = !focused;

  const ab = $('attackBar');
  if (!focused || !focused.attacks || !focused.attacks.length) {
    ab.innerHTML = '<span class=""muted"">Select an enemy to trigger its attacks.</span>';
  } else {
    const af = document.createDocumentFragment();
    const lbl = document.createElement('span'); lbl.textContent = 'Trigger attack:'; af.appendChild(lbl);
    focused.attacks.forEach((a, idx) => {
      const b = document.createElement('button');
      b.className = 'ui';
      b.textContent = a;
      b.onclick = () => act({ type: 'triggerEnemyAttack', id: focused.id, index: idx });
      af.appendChild(b);
    });
    ab.replaceChildren(af);
  }

  renderEnemyFields(focused);
}

function renderEnemyFields(focused) {
  const fields = state.focusedEnemyFields || [];
  const key = (focused ? focused.id : 0) + ':' + fields.map(f => f.section + '.' + f.name).join(',');
  const box = $('enemyFields');
  if (!focused || !fields.length) {
    if (lastEnemyFieldsKey !== 'empty') {
      lastEnemyFieldsKey = 'empty';
      box.innerHTML = '<div class=""muted"">Select an enemy to tune its numbers.</div>';
    }
    return;
  }

  if (key !== lastEnemyFieldsKey) {
    lastEnemyFieldsKey = key;
    const frag = document.createDocumentFragment();
    let currentSection = null;
    let grid = null;
    fields.forEach(f => {
      if (f.section !== currentSection) {
        currentSection = f.section;
        const h = document.createElement('div');
        h.className = 'section-sub';
        h.textContent = currentSection;
        frag.appendChild(h);
        grid = document.createElement('div');
        grid.className = 'fields-grid';
        frag.appendChild(grid);
      }
      const lbl = document.createElement('div');
      lbl.className = 'field-label';
      lbl.textContent = f.label;
      const inp = makeFieldInput(f, val => act({
        type: 'setEnemyField', id: state.focusedEnemyId, section: f.section, field: f.name, value: String(val)
      }));
      inp.dataset.efKey = f.section + '.' + f.name;
      grid.append(lbl, inp);
    });
    box.replaceChildren(frag);
  } else {
    fields.forEach(f => {
      const inp = box.querySelector('[data-ef-key=""' + CSS.escape(f.section + '.' + f.name) + '""]');
      if (inp && document.activeElement !== inp) syncInput(inp, f);
    });
  }
}

function renderPlayer() {
  const has = state.hasPlayer;
  const slider = $('hpSlider');
  slider.disabled = !has;
  if (has) {
    slider.max = Math.max(1, state.playerMaxHealth);
    if (document.activeElement !== slider) slider.value = state.playerHealth;
    $('hpLabel').textContent = Math.round(state.playerHealth) + ' / ' + Math.round(state.playerMaxHealth);
  } else {
    $('hpLabel').textContent = '-';
  }
  $('btnPHeal').disabled = !has;
  $('chkInvinc').disabled = !has; $('chkInvinc').checked = state.invincible;
  $('chkNoCd').disabled = !has; $('chkNoCd').checked = state.noCooldowns;
  $('btnButtons').disabled = !has && !state.hasMap;
  $('btnTickets').disabled = !state.hasActiveRun;
  $('moneyInfo').textContent = state.coins + ' buttons' + (state.hasActiveRun ? '' : '. Tickets require an active run started from the menu.');
  $('btnUndoPlayer').disabled = state.playerChangedCount === 0;
  $('btnExportPlayer').disabled = !has;

  const assets = state.playerAssets || [];
  const key = assets.map(a => a.name + ':' + a.fields.length).join('|');
  const box = $('playerAssets');
  if (!assets.length) {
    if (lastPlayerAssetsKey !== 'empty') {
      lastPlayerAssetsKey = 'empty';
      box.innerHTML = '<div class=""muted"">Enter a room to edit PlayerConfig, PlayerData and ScissorsWeaponData live.</div>';
    }
    return;
  }

  if (key !== lastPlayerAssetsKey) {
    lastPlayerAssetsKey = key;
    const frag = document.createDocumentFragment();
    assets.forEach(a => {
      const head = document.createElement('div');
      head.className = 'row';
      head.style.justifyContent = 'space-between';
      head.style.marginTop = '10px';
      const title = document.createElement('div');
      title.className = 'section-sub';
      title.style.margin = '0';
      title.textContent = a.name;
      const undo = document.createElement('button');
      undo.className = 'ui';
      undo.textContent = 'Undo ' + a.name;
      undo.dataset.undoAsset = a.name;
      undo.onclick = () => act({ type: 'undoPlayerTuning', asset: a.name });
      head.append(title, undo);
      frag.appendChild(head);

      const grid = document.createElement('div');
      grid.className = 'fields-grid';
      a.fields.forEach(f => {
        const lbl = document.createElement('div');
        lbl.className = 'field-label' + (f.changed ? ' changed' : '');
        lbl.textContent = f.label;
        lbl.dataset.plLbl = a.name + '.' + f.name;
        const inp = makeFieldInput(f, val => act({
          type: 'setPlayerField', asset: a.name, field: f.name, value: String(val)
        }));
        inp.dataset.plKey = a.name + '.' + f.name;
        grid.append(lbl, inp);
      });
      frag.appendChild(grid);
    });
    box.replaceChildren(frag);
  } else {
    assets.forEach(a => {
      const undo = box.querySelector('[data-undo-asset=""' + CSS.escape(a.name) + '""]');
      if (undo) undo.disabled = !a.hasChanges;
      a.fields.forEach(f => {
        const lbl = box.querySelector('[data-pl-lbl=""' + CSS.escape(a.name + '.' + f.name) + '""]');
        if (lbl) lbl.classList.toggle('changed', f.changed);
        const inp = box.querySelector('[data-pl-key=""' + CSS.escape(a.name + '.' + f.name) + '""]');
        if (inp && document.activeElement !== inp) syncInput(inp, f);
      });
    });
  }
}

function renderRooms() {
  $('roomRow').max = Math.max(1, state.mapRows || 8);
  $('roomScene').max = Math.max(1, state.scenesPerAct || 3);
  $('btnLoadMap').disabled = state.hasMap;
  $('btnApplyLayout').disabled = !state.canJumpRooms;
  document.querySelectorAll('.jump').forEach(b => b.disabled = !state.canJumpRooms);
  $('btnKillWave').disabled = !state.canJumpRooms;
  $('btnBackMap').disabled = !state.canJumpRooms;

  const layouts = state.layouts || [];
  const key = layouts.join('|');
  if (key !== lastLayoutsKey) {
    lastLayoutsKey = key;
    const sel = $('roomLayout');
    const prev = sel.value;
    sel.innerHTML = '<option value="""">Random (same as map)</option>';
    layouts.forEach(l => {
      const opt = document.createElement('option');
      opt.value = l; opt.textContent = l;
      sel.appendChild(opt);
    });
    sel.value = layouts.includes(prev) ? prev : '';
  }
}

function makeFieldInput(f, onCommit) {
  if (f.kind === 'bool') {
    const inp = document.createElement('input');
    inp.type = 'checkbox';
    inp.checked = f.value === 'true';
    inp.onchange = () => onCommit(inp.checked ? 'true' : 'false');
    return inp;
  }
  const inp = document.createElement('input');
  inp.type = 'number';
  inp.step = f.kind === 'int' ? '1' : 'any';
  inp.value = f.value;
  inp.onchange = () => { if (inp.value !== '') onCommit(inp.value); };
  inp.onkeydown = e => { if (e.key === 'Enter') { inp.blur(); } };
  return inp;
}

function syncInput(inp, f) {
  if (f.kind === 'bool') inp.checked = f.value === 'true';
  else if (inp.value !== f.value) inp.value = f.value;
}

function renderAll() {
  const parts = [];
  if (state.sceneName) parts.push('Scene: ' + state.sceneName);
  if (state.lanUrl && state.pin) parts.push('LAN: ' + state.lanUrl + ' (PIN ' + state.pin + ')');
  $('sceneTag').textContent = parts.join('  ·  ');
  $('btnPause').classList.toggle('on', state.paused);
  document.querySelectorAll('.time-bar .spd').forEach(b => {
    b.classList.toggle('on', Math.abs(parseFloat(b.dataset.s) - state.speed) < 0.01);
  });
  renderNotice();
  renderItems();
  renderEnemies();
  renderPlayer();
  renderRooms();
}

async function poll(fromPinSubmit) {
  if (busy || (pinLocked && !fromPinSubmit)) return;
  busy = true;
  try {
    const res = await fetch('/api/state', { cache: 'no-store', headers: authHeaders() });
    if (res.status === 401) {
      setConn(true);
      showPinPrompt(fromPinSubmit ? 'Incorrect PIN.' : '');
      return;
    }
    if (!res.ok) throw new Error();
    state = await res.json();
    hidePinPrompt();
    setConn(true);
    renderAll();
  } catch {
    setConn(false);
  } finally {
    busy = false;
  }
}

poll();
setInterval(poll, 300);
</script>
</body>
</html>";
}
#endif
