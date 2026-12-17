/* Leonida Nights : page principale. Le cœur reste en C# ; cette page ne fait que montrer l'état et envoyer des ordres.
   C# -> page : window.chrome.webview "message" (un objet d'état). Page -> C# : postMessage({ act, ... }).
   Hors du lanceur (aperçu dans un navigateur), un état de démonstration remplace C#. */
(function () {
  'use strict';
  var W = 1672, H = 941;
  var $ = function (s, r) { return (r || document).querySelector(s); };
  var wv = window.chrome && window.chrome.webview;
  var state = {};
  var page = 'jouer', tab = 'voir';

  function send(o) { if (wv) wv.postMessage(o); else console.log('→ C#', o); }

  /* ---- mise à l'échelle du cadre 1672 x 941 ---- */
  function fit() {
    if (document.body.dataset.mode === 'companion') return;
    var s = Math.min(innerWidth / W, innerHeight / H);
    $('#stage').style.transform = 'scale(' + s + ') translate(' + (-W / 2) + 'px,' + (-H / 2) + 'px)';
  }
  addEventListener('resize', fit); fit();

  /* ---- le ciel suit l'horloge du PC ---- */
  function sky() {
    var h = new Date().getHours() + new Date().getMinutes() / 60, p;
    if (h >= 21 || h < 5) p = 'nuit'; else if (h >= 18.5 || h < 5.5) p = 'bleue'; else p = 'dore';
    if (state.sky) p = state.sky;
    document.body.dataset.sky = p;
  }
  sky(); setInterval(sky, 60000);

  /* ---- parallaxe à la souris (±10 px) ---- */
  addEventListener('mousemove', function (e) {
    var r = document.documentElement.style;
    r.setProperty('--px', ((e.clientX / innerWidth - .5) * -20).toFixed(1) + 'px');
    r.setProperty('--py', ((e.clientY / innerHeight - .5) * -12).toFixed(1) + 'px');
  });

  /* ---- affichage de l'état ---- */
  function pct(v) { return Math.max(0, Math.min(100, v)); }
  function ring(id, v, max) { var el = $(id); if (el) el.style.strokeDashoffset = 100 - pct(v / max * 100); }
  function fmt1(n) { return (Math.round(n * 10) / 10).toString().replace('.', ','); }

  function render() {
    var s = state, play = $('#play-label'), note = $('#play-note');
    var install = s.engineInstalled === false;
    document.body.classList.toggle('install', install);
    document.body.classList.toggle('ready', !!s.ready && !install);
    play.textContent = s.busy ? 'En cours…' : install ? 'Installer le moteur' : 'Jouer';
    note.hidden = !install && !s.note;
    note.textContent = install ? 'LARP n\'est pas encore sur ce PC : un clic le télécharge et le vérifie (environ 130 Mo).' : (s.note || '');
    $('#chip-engine').textContent = s.engine || 'LARP';
    $('#chip-upscaler').textContent = s.upscaler || 'FSR 3 · Qualité';
    $('#chip-fps').textContent = s.fpsLimit ? 'Limite ' + s.fpsLimit + ' FPS' : 'Sans limite';
    if (s.lastFps != null) { $('#last-fps').textContent = Math.round(s.lastFps); ring('#ring-last-arc', s.lastFps, 60); }
    if (s.gpu != null) { $('#g-gpu').textContent = Math.round(s.gpu) + ' %'; ring('#g-gpu-arc', s.gpu, 100); }
    if (s.cpu != null) { $('#g-cpu').textContent = Math.round(s.cpu) + ' %'; ring('#g-cpu-arc', s.cpu, 100); }
    if (s.vram != null) { $('#g-vram').textContent = fmt1(s.vram) + ' Go'; ring('#g-vram-arc', s.vram, s.vramTotal || 8); }
    if (s.game) {
      $('#game-fps').textContent = Math.round(s.gameFps || 0); ring('#ring-game-arc', s.gameFps || 0, 60);
      $('#game-temp').textContent = s.temp != null ? Math.round(s.temp) + ' °C' : '- °C';
      $('#game-shaders').textContent = s.shaders != null ? Math.round(s.shaders) + ' %' : '- %';
    }
    if (document.body.dataset.mode === 'drawer' && page === 'machine' && tab === 'voir') drawBody();
  }
  window.leonidaGo = function (p) { if (p === 'compagnon') setMode('companion'); else { var a = p.split(':'); go(a[0]); if (a[1]) openTab(a[1]); } };
  window.leonidaState = function (o) {
    for (var k in o) state[k] = o[k];
    if (o.mode) setMode(o.mode); sky(); render();
    if ((o.settings || o.garage || o.hw || o.toast != null) && document.body.dataset.mode === 'drawer') drawBody();
  };
  if (wv) wv.addEventListener('message', function (e) { window.leonidaState(typeof e.data === 'string' ? JSON.parse(e.data) : e.data); });

  /* ---- modes : accueil, tiroir, compagnon ---- */
  function setMode(m) { document.body.dataset.mode = m; $('#drawer').setAttribute('aria-hidden', m === 'drawer' ? 'false' : 'true'); fit(); }

  var TITLES = { garage: 'Garage', machine: 'Machine', partage: 'Partage', reglages: 'Réglages' };
  var TABS = { machine: ['voir', 'comprendre', 'tester', 'fiche'], garage: ['voitures', 'iPhone', 'argent'], partage: ['rapports', 'profils'], reglages: ['image', 'jeu', 'moteur', 'lanceur'] };
  var LABEL = { voir: 'Voir', comprendre: 'Comprendre', tester: 'Tester', fiche: 'Fiche', voitures: 'Voitures', iPhone: 'iPhone', argent: 'Argent', rapports: 'Rapports', profils: 'Profils', image: 'Image', jeu: 'Jeu', moteur: 'Moteur', lanceur: 'Lanceur' };

  function openTab(k) {
    if (TABS[page].indexOf(k) < 0) return;
    tab = k; state.toast = '';
    [].forEach.call($('#tabs').children, function (x) { x.setAttribute('aria-selected', x.dataset.tab === k); });
    drawBody();
  }

  function go(p) {
    page = p; state.toast = '';
    [].forEach.call(document.querySelectorAll('.dk'), function (b) { if (b.dataset.page === p) b.setAttribute('aria-current', 'page'); else b.removeAttribute('aria-current'); });
    if (p === 'jouer') { setMode('home'); return; }
    tab = TABS[p][0];
    $('#drawer-title').textContent = TITLES[p];
    var t = $('#tabs'); t.innerHTML = '';
    TABS[p].forEach(function (k) { var b = document.createElement('button'); b.setAttribute('role', 'tab'); b.dataset.tab = k; b.textContent = LABEL[k]; b.setAttribute('aria-selected', k === tab); t.appendChild(b); });
    setMode('drawer'); drawBody();
  }

  var ICON = {
    gpu: '<svg viewBox="0 0 60 44"><rect x="4" y="9" width="46" height="26" rx="3"/><circle cx="29" cy="22" r="8"/><path d="M50 14h6M50 30h6M10 35v5M18 35v5"/></svg>',
    ram: '<svg viewBox="0 0 60 44"><rect x="3" y="12" width="54" height="20" rx="2"/><rect x="10" y="17" width="9" height="9"/><rect x="25" y="17" width="9" height="9"/><rect x="40" y="17" width="9" height="9"/><path d="M8 32v6M16 32v6M24 32v6M32 32v6M40 32v6M48 32v6"/></svg>',
    cpu: '<svg viewBox="0 0 60 44"><rect x="16" y="6" width="28" height="32" rx="3"/><rect x="23" y="14" width="14" height="16"/><path d="M22 2v4M30 2v4M38 2v4M22 38v4M30 38v4M38 38v4M12 14h4M12 22h4M12 30h4M44 14h4M44 22h4M44 30h4"/></svg>',
    sh: '<svg viewBox="0 0 60 44"><path d="M30 5L54 16 30 27 6 16zM6 24l24 11 24-11M6 31l24 11 24-11"/></svg>',
    gauge: '<svg viewBox="0 0 64 40"><path d="M6 36A26 26 0 0 1 58 36M32 36l9-15"/></svg>'
  };
  function card(icon, label, value, warn) { return '<div class="card' + (warn ? ' warn' : '') + '">' + ICON[icon] + '<i></i><div><span>' + label + '</span><b>' + value + '</b></div></div>'; }
  function line(t) { return '<p>' + t + '</p>'; }

  var GROUPS = {
    image: ['upscaler', 'upscaler_mode', 'upscaler_sharpening', 'frame_generation', 'frame_generator', 'texture_detail'],
    jeu: ['frame_rate', 'stream_budget', 'controls', 'prompts', 'ds_triggers'],
    moteur: ['console', 'dred']
  };
  var OPT = { 'default': 'Réglage du jeu', off: 'Désactivé', fsr: 'FSR', dlss: 'DLSS', quality: 'Qualité', balanced: 'Équilibré', performance: 'Performance',
    'ultra performance': 'Ultra', full: 'Complet', '1 level down': '−1 niveau', '2 levels down': '−2 niveaux', pad: 'Manette', mnk: 'Clavier-souris',
    auto: 'Auto', playstation: 'PlayStation', xbox: 'Xbox', keys: 'Touches', '2x': '2x', s: 'Series S', x: 'Series X' };
  function optLabel(k, v) {
    if (k === 'ds_triggers' || k === 'dred') { if (OPT[v] && v !== '1' && v !== '0') return OPT[v]; return v === '1' ? 'Activé' : v === '0' ? 'Coupé' : v; }
    if (k === 'frame_rate') return v + ' FPS';
    if (k === 'stream_budget' && /^\d+$/.test(v)) return v + ' Mo';
    if (k === 'upscaler_sharpening' && v === 'off') return 'Aucune';
    return OPT[v] || v;
  }
  function esc(t) { return String(t).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;'); }
  function toast() { return state.toast ? '<p class="toast">' + esc(state.toast) + '</p>' : ''; }

  function settingsBody(group) {
    var h = '';
    if (state.engineInstalled === false) return line('Le moteur n\'est pas encore installé : les réglages apparaissent après son installation.') + '<button class="cta" data-chip="engine">Installer le moteur</button>';
    if (!state.settings) { need('settings'); return line('Lecture des réglages…'); }
    var by = {}; state.settings.forEach(function (f) { by[f.k] = f; });
    h += '<div class="opts">';
    GROUPS[group].forEach(function (k) {
      var f = by[k]; if (!f) return;
      h += '<div class="opt"><span>' + esc(f.label) + '</span><div class="seg">';
      f.opts.forEach(function (v) { h += '<button type="button" data-set="' + esc(k) + '" data-val="' + esc(v) + '" aria-pressed="' + (v === f.v) + '"' + (state.game ? ' disabled' : '') + '>' + esc(optLabel(k, v)) + '</button>'; });
      h += '</div></div>';
    });
    h += '</div>';
    if (state.game) h += '<p class="muted">Réglages bloqués pendant la partie.</p>';
    return h + toast();
  }

  function legacyBody() {
    return '<div class="lines">' + line('Cette page garde pour l\'instant son contenu d\'avant : <b>' + esc(LABEL[tab] || tab) + '</b>.') +
      '<button class="cta legacy" data-act="legacy" data-page="' + page + '" data-tab="' + tab + '">Ouvrir ' + esc((TITLES[page] || '').toLowerCase()) + ' (ancienne présentation)</button></div>';
  }

  function garageBody() {
    var g = state.garage; need('garage');
    if (!g) return line('Lecture de l\'état du mod…');
    var msg = g.state === 'ready' ? 'Mod prêt' : g.state === 'wait' ? 'En attente de ta partie' : 'Jeu fermé : lance la partie pour utiliser le garage';
    var h = '<p class="state ' + g.state + '">● ' + msg + '</p><div class="orders">';
    g.orders.forEach(function (o) { h += '<button type="button" class="ord' + (o.car ? ' car' : '') + '" data-garage="' + o.n + '"' + (g.state === 'ready' ? '' : ' disabled') + '>' + (o.car ? '' : '') + esc(o.t) + '</button>'; });
    return h + '</div>' + toast();
  }

  function ficheBody() {
    var x = state.hw; need('hw');
    if (!x) return line('Lecture de la machine…');
    function row(k, v) { return '<p><b>' + k + '</b> ' + esc(v) + '</p>'; }
    return '<div class="facts">' +
      row('Carte', x.gpu + (x.vramMb ? ' · ' + fmt1(x.vramMb / 1024) + ' Go' : '')) + row('Pilote', x.driver || '-') +
      row('Processeur', x.cpu + (x.cores ? ' · ' + x.cores + ' cœurs / ' + x.threads + ' threads' : '')) + row('Mémoire', x.ramGb + ' Go') +
      row('Carte mère', x.board || '-') + row('Resizable BAR', x.rebar) +
      row('Windows', x.os || '-') + row('Disque du jeu', x.disk || '-') + '</div>';
  }

  function lanceurBody() {
    return '<div class="lines">' + line('Interface <b>Heure bleue</b> (bêta). Les sauvegardes, la vie privée et les profils restent dans l\'ancienne page Réglages.') +
      '<div class="row"><button class="cta legacy" data-act="legacy" data-page="reglages" data-tab="lanceur">Ouvrir les anciens réglages</button>' +
      '<button class="cta ghost" data-act="oldui">Revenir à l\'ancienne interface</button></div></div>';
  }

  var asked = {};
  function need(a) { if (!asked[a]) { asked[a] = 1; send({ act: a }); } }
  setInterval(function () { if (document.body.dataset.mode === 'drawer' && page === 'garage' && tab === 'voitures') send({ act: 'garage' }); }, 3000);

  function drawBody() {
    var s = state, b = $('#drawer-body'), h = '';
    if (page === 'machine' && tab === 'voir') {
      h += '<div class="cards">' +
        card('gpu', 'Carte', s.temp != null ? Math.round(s.temp) + ' °C' : '- °C') +
        card('ram', 'Mémoire carte', s.vram != null ? fmt1(s.vram) + ' / ' + fmt1(s.vramTotal || 8) + ' Go' : '-') +
        card('cpu', 'Processeur', s.cpu != null ? Math.round(s.cpu) + ' %' : '- %') +
        card('sh', 'Shaders', s.shaders != null ? Math.round(s.shaders) + ' %' : '- %') + '</div>';
      if (s.power === false) h += '<div class="notice">' + ICON.gauge + '<i class="sep"></i><span>L\'alimentation bride ton processeur</span><button class="cta" data-act="power">Corriger en un clic</button></div>';
      else h += '<div class="notice ok"><span>Rien ne bride ton PC</span></div>';
    } else if (page === 'machine' && tab === 'fiche') h = ficheBody();
    else if (page === 'garage' && tab === 'voitures') h = garageBody();
    else if (page === 'reglages' && GROUPS[tab]) h = settingsBody(tab);
    else if (page === 'reglages' && tab === 'lanceur') h = lanceurBody();
    else h = legacyBody();
    b.innerHTML = h;
  }

  /* ---- clics ---- */
  document.addEventListener('click', function (e) {
    var t = e.target.closest('button, li'); if (!t) return;
    if (t.dataset.page && t.classList.contains('dk')) { go(page === t.dataset.page && page !== 'jouer' ? 'jouer' : t.dataset.page); return; }
    if (t.parentNode.id === 'tabs') { openTab(t.dataset.tab); return; }
    if (t.dataset.set) { send({ act: 'set', key: t.dataset.set, value: t.dataset.val }); return; }
    if (t.dataset.garage) { send({ act: 'garage', n: +t.dataset.garage }); return; }
    if (t.dataset.chip) { send({ act: 'chip', chip: t.dataset.chip, dir: e.shiftKey ? -1 : 1 }); return; }
    if (t.dataset.act === 'legacy') { send({ act: 'legacy', page: t.dataset.page, tab: t.dataset.tab }); return; }
    if (t.dataset.act) { send({ act: t.dataset.act }); }
  });

  /* ---- clavier et manette (la manette arrive du C# sous forme de touches) ---- */
  var chipFocus = null;
  addEventListener('keydown', function (e) {
    var pal = $('#palette');
    if (e.key === '/' && pal.hidden && document.activeElement.tagName !== 'INPUT') { e.preventDefault(); openPalette(); return; }
    if (e.key === 'Escape') { if (!pal.hidden) { pal.hidden = true; return; } if (document.body.dataset.mode === 'drawer') { go('jouer'); return; } }
    if (document.activeElement.tagName === 'INPUT') return;
    if (e.key === 'Enter' && document.body.dataset.mode === 'home' && !document.activeElement.closest('button')) { send({ act: 'play' }); return; }
    var chip = document.activeElement.closest && document.activeElement.closest('.chip');
    if (chip && (e.key === 'ArrowLeft' || e.key === 'ArrowRight')) { e.preventDefault(); send({ act: 'chip', chip: chip.dataset.chip, dir: e.key === 'ArrowLeft' ? -1 : 1 }); }
    var dks = [].slice.call(document.querySelectorAll('.dk')), i = dks.indexOf(document.activeElement);
    if (i >= 0 && (e.key === 'ArrowLeft' || e.key === 'ArrowRight')) { e.preventDefault(); dks[(i + (e.key === 'ArrowRight' ? 1 : dks.length - 1)) % dks.length].focus(); }
  });

  /* ---- recherche d'un réglage ---- */
  var index = [];
  function openPalette() { var p = $('#palette'); p.hidden = false; send({ act: 'index' }); $('#palette-q').value = ''; fillPalette(''); $('#palette-q').focus(); }
  function fillPalette(q) {
    var ul = $('#palette-r'); ul.innerHTML = ''; q = q.toLowerCase();
    index.filter(function (x) { return !q || x.t.toLowerCase().indexOf(q) >= 0 || (x.g || '').toLowerCase().indexOf(q) >= 0; }).slice(0, 12).forEach(function (x) {
      var li = document.createElement('li'), sm = document.createElement('small'); li.textContent = x.t; sm.textContent = x.g || ''; li.appendChild(sm); li.onclick = function () { $('#palette').hidden = true; for (var g in GROUPS) if (GROUPS[g].indexOf(x.k) >= 0) { go('reglages'); openTab(g); return; } }; ul.appendChild(li);
    });
  }
  $('#palette-q').addEventListener('input', function (e) { fillPalette(e.target.value); });
  window.leonidaIndex = function (a) { index = a; fillPalette($('#palette-q').value); };

  /* ---- démonstration, hors du lanceur ---- */
  if (!wv) {
    var q = new URLSearchParams(location.search);
    window.leonidaState({ ready: true, engineInstalled: q.get('install') !== '1', engine: 'LARP 4.7.4', upscaler: 'FSR 3 · Qualité', fpsLimit: 60, lastFps: 58, gpu: 62, cpu: 48, vram: 5.8, vramTotal: 8, temp: 41, shaders: 100, power: false, game: true, gameFps: 61 });
    var F = function (k, label, v, opts) { return { k: k, label: label, v: v, opts: opts }; };
    window.leonidaState({
      settings: [F('console', 'Console', 's', ['s', 'x']), F('upscaler', 'Upscaler', 'fsr', ['default', 'off', 'fsr', 'dlss']), F('upscaler_mode', 'Mode FSR / DLSS', 'quality', ['default', 'quality', 'balanced', 'performance', 'ultra performance']),
        F('upscaler_sharpening', 'Netteté', '0.4', ['default', 'off', '0.2', '0.4', '0.6', '0.8', '1']), F('frame_generation', 'Génération d\'images', 'off', ['off', '2x']), F('frame_generator', 'Générateur', 'fsr', ['fsr', 'dlss']),
        F('frame_rate', 'Limite de FPS', '60', ['30', '40', '60']), F('stream_budget', 'Budget streaming (Mo)', 'default', ['default', '2000', '2500', '3000']), F('texture_detail', 'Détail des textures', 'default', ['default', 'full', '1 level down', '2 levels down']),
        F('controls', 'Mode de contrôle', 'pad', ['auto', 'pad', 'mnk']), F('prompts', 'Boutons affichés', 'playstation', ['auto', 'playstation', 'xbox', 'keys']), F('ds_triggers', 'Gâchettes DualSense', '1', ['auto', '1', '0']), F('dred', 'Diagnostic GPU', '1', ['1', '0'])],
      garage: { state: 'ready', orders: [{ n: 0, t: 'Soigner + armure' }, { n: 1, t: 'Réparer le véhicule' }, { n: 2, t: 'Une étoile en moins' }, { n: 3, t: 'Une étoile en plus' }, { n: 4, t: 'Météo suivante' }, { n: 5, t: 'Tempesta', car: true }, { n: 6, t: 'Itali RSX', car: true }, { n: 7, t: 'Emerus', car: true }, { n: 8, t: 'Furia', car: true }, { n: 9, t: 'Banshee', car: true }, { n: 10, t: 'Coquette', car: true }, { n: 11, t: '\'90 Elegy', car: true }, { n: 12, t: 'Dominator', car: true }] },
      hw: { gpu: 'AMD Radeon RX 6600', driver: '32.0.21025', vramMb: 8192, cpu: 'Ryzen 5 5600', cores: 6, threads: 12, ramGb: 32, board: 'MSI B550', os: 'Windows 11', disk: 'SSD NVMe', rebar: 'oui' }
    });
    if (q.get('mode')) setMode(q.get('mode'));
    if (q.get('page')) go(q.get('page'));
    if (q.get('sky')) document.body.dataset.sky = q.get('sky');
    window.leonidaIndex([{ t: 'Limite de FPS', g: 'Jeu', k: 'frame_rate' }, { t: 'Upscaler', g: 'Image', k: 'upscaler' }]);
  } else send({ act: 'ready' });
})();
