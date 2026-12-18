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


  // The terminal is decorative only: no game data or commands are printed.
  var WARP = {zoom:2450, terminal:3800, settle:9500, absent:8500, timeout:90000};
  var warp = null, warpId = 0, warpLaunchUntil = 0, warpReduced = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  var warpSignals = ['LEONIDA // NIGHTLINK','GTA VI :: VICE_CITY','OCEAN_DRIVE / CH.06','LARP :: HANDSHAKE','[CANAL 01]'];
  function warpFrame(seed, lines, cols) {
    var rows = [], tokens = ['LARP::','0x','//','>','[SYNC]','[NET]','[VM]','[MAP]','[BOOT]','[IO]','::'];
    var glyphs = '0123456789ABCDEF|/:+._-';
    for (var y = 0; y < lines; y++) {
      var row = tokens[(y + seed) % tokens.length] + ' ';
      for (var x = 0; x < cols; x++) {
        seed = (Math.imul(seed,1664525) + 1013904223) >>> 0;
        row += (x % 14 === 13) ? ' ' : glyphs[(seed >>> 24) % glyphs.length];
      }
      if (lines > 10 && y % 9 === 3) {
        var signal = warpSignals[(y + Math.floor(seed / 1e9)) % warpSignals.length];
        var pos = 12 + y % 32;
        row = row.slice(0,pos) + '  ' + signal + '  ' + row.slice(pos + signal.length + 4);
      }
      rows.push(row);
    }
    if (lines > 10) {
      rows[6] = '  LEONIDA // SESSION_06  ' + rows[6];
      rows[23] = '  GTA VI :: VICE_CITY   ' + rows[23];
    }
    return rows;
  }
  function warpPaint(frame) {
    $('#warp-code').textContent = warpFrame(81 + frame * 177, 52, 200).join('\n');
    var panel = warpFrame(91 + frame * 191, 6, 15);
    panel[0] = 'LEONIDA // 06';
    panel[3] = 'GTA VI > LARP';
    $('#warp-local-code').innerHTML = panel.map(function (row, i) {
      return '<tspan x="1528" dy="' + (i ? 5 : 0) + '">' + row.replace(/>/g, '&gt;') + '</tspan>';
    }).join('');
  }

  var warpOpening = ['Ouvre le passage. VODKA tourne déjà ?', 'Je suis le journal du moteur. Dès que la fenêtre est prête, je te laisse la main.'];
  var warpStory = [
    {at:10000, lines:['On est coincés ?', 'Non. La fenêtre est ouverte, mais le rendu est encore en préparation. Je garde la borne au premier plan.']},
    {at:18500, lines:['Tu vois quoi de l’autre côté ?', 'Le compteur bouge. Je le laisse travailler. Tu peux reprendre la main sans relancer le moteur.']},
    {at:30000, lines:['Les chiffres, c’est bien ceux de VODKA ?', 'Oui. La ligne « Journal moteur » vient du démarrage en cours. Aucun pourcentage estimé.']},
    {at:46000, lines:['Tu sauras quand ouvrir ?', 'Je surveille les premières images du jeu, pas juste l’apparition d’une fenêtre noire.']},
    {at:63000, lines:['Garde la ligne.', 'Le signal tient. Le prochain changement du moteur s’affichera ici.']},
    {at:88000, lines:['Faut-il que je fasse quelque chose ?', 'Non. Si tu veux voir l’écran du moteur maintenant, « Passer au jeu » laisse la compilation continuer.']},
    {at:114000, lines:['Encore là ?', 'Oui. On reste sur le canal 06. Le journal est toujours visible en dessous.']},
    {at:144000, lines:['Ne relance pas le moteur.', 'Je garde la fenêtre ouverte et le compteur à l’écran.']}
  ];
  function warpCliLines(lines) {
    $('#warp-cli-user-text').textContent = lines[0];
    $('#warp-cli-reply-text').textContent = lines[1];
  }
  function warpTokenEstimate(text) {
    // Decorative estimate only, not a model tokenizer or any service usage.
    return Math.max(1, Math.ceil(Array.from(text.trim()).length / 4));
  }
  function warpShowTokens() {
    var counts = warp.tokens;
    $('#warp-token-total').textContent = (counts.input + counts.output).toLocaleString('fr-FR');
    $('#warp-token-details').textContent = counts.input + ' entr. · ' + counts.output + ' sort. · ' + counts.turns + (counts.turns === 1 ? ' tour' : ' tours');
  }
  function warpTypePrompt(id, lines) {
    var draft = $('#warp-idle'), status = $('#warp-typing-state');
    var step = ++warp.turn, chars = Array.from(lines[0]), elapsed = 190;
    var counts = warp.tokens, baseOut = counts.output, replyTokens = warpTokenEstimate(lines[1]);
    draft.textContent = '';
    status.textContent = '';
    draft.classList.toggle('is-typing',true);
    function stillTyping() { return warp.turn === step && !state.gameWindow; }
    if (!warpReduced) chars.forEach(function (ch, i) {
      elapsed += 34 + (i * 13 % 34) + (/[.,?]/.test(ch) ? 107 : 0);
      var shown = chars.slice(0, i + 1).join('');
      warpAfter(id, elapsed, function () { if (stillTyping()) draft.textContent = shown; });
    });
    var sentAt = warpReduced ? 100 : elapsed + 245;
    warpAfter(id, sentAt, function () {
      if (!stillTyping()) return;
      counts.input += warpTokenEstimate(lines[0]); counts.turns++; warpShowTokens();
      warpCliLines(lines);
      $('#warp-cli-user').hidden = false; $('#warp-cli-reply').hidden = true;
      draft.textContent = '';
      status.textContent = 'Claude rédige…';
    });
    warpAfter(id, sentAt + (warpReduced ? 200 : 830), function () {
      if (!stillTyping()) return;
      $('#warp-cli-reply').hidden = false;
      status.textContent = '';
      draft.classList.toggle('is-typing',false);
      draft.textContent = 'En écoute sur le canal 06';
    });
    var frames = warpReduced ? 1 : 7;
    for (var n = 1; n <= frames; n++) (function (index) {
      warpAfter(id, sentAt + (warpReduced ? 200 : 830 + 110 * index), function () {
        if (!stillTyping()) return;
        counts.output = baseOut + Math.ceil(replyTokens * index / frames);
        warpShowTokens();
      });
    })(n);
  }
  function warpLongStory(id) {
    warpStory.forEach(function (beat) {
      warpAfter(id, beat.at, function () {
        if (!state.gameWindow) warpTypePrompt(id, beat.lines);
      });
    });
  }
  function warpFit() {
    var s = Math.min(innerWidth / W, innerHeight / H);
    var x = (1556 - W / 2) * s + innerWidth / 2;
    var y = (434 - H / 2) * s + innerHeight / 2;
    var css = document.documentElement.style;
    css.setProperty('--warp-x', x + 'px'); css.setProperty('--warp-y', y + 'px');
    css.setProperty('--warp-dx', (innerWidth / 2 - x) + 'px');
    css.setProperty('--warp-dy', (innerHeight / 2 - y) + 'px');
    return x >= 0 && x <= innerWidth && y >= 0 && y <= innerHeight;
  }
  addEventListener('resize', warpFit);
  function warpAfter(id, duration, fn) { setTimeout(function () { if (warp && warp.id === id) fn(); }, duration); }
  function warpClose() {
    if (!warp) return;
    clearInterval(warp.loop); warp = null;
    ['warp-active','warp-zoom','warp-terminal'].forEach(function (name) { document.body.classList.remove(name); });
    $('#warp-terminal').hidden = true; $('#warp-status').hidden = true;
    $('#warp-cli').hidden = true; $('#warp-cli-user').hidden = true; $('#warp-cli-reply').hidden = true; $('#play-btn').removeAttribute('aria-busy');
  }
  function warpSkip() { if (wv) send({act:"play-skip"}); warpClose(); }
  $('#warp-skip').addEventListener('click', warpSkip);
  function requestPlay() {
    if (warp || state.busy || Date.now() < warpLaunchUntil) return;
    if (state.engineInstalled === true && !state.game && document.body.dataset.mode === 'home') {
      var id = ++warpId, frame = 0, inView = warpFit();
      warp = {id:id, started:Date.now(), sawProcess:false, turn:0, tokens:{input:0,output:0,turns:0}};
      document.body.classList.toggle('warp-active', true);
      $('#play-btn').setAttribute('aria-busy','true');
      warpPaint(frame);
      if (!warpReduced) warp.loop = setInterval(function () { warpPaint(++frame); }, 125);
      warpAfter(id, WARP.zoom, function () { if (!warpReduced && inView) document.body.classList.toggle('warp-zoom',true); });
      warpAfter(id, WARP.terminal, function () {
        $('#warp-terminal').hidden = false; $('#warp-status').hidden = false;
        var named = state.warpAlias || '';
        $('#warp-cli-command').textContent = (named ? aliasGlyph(named) + ' ' + named : 'invité') + '@vice:~$ claude';
        $('#warp-cli-user').hidden = true; $('#warp-cli-reply').hidden = true;
        $('#warp-cli').hidden = false;
        warpShowTokens();
        warpTypePrompt(id, named ? [warpOpening[0], 'Canal ouvert, ' + named + '. Je surveille le démarrage du moteur.'] : warpOpening);
        $('#warp-status-text').textContent = 'Démarrage du jeu';
        // Let the browser paint the overlay before fading it in.
        warpAfter(id, 20, function () { document.body.classList.toggle('warp-terminal',true); });
        // Keep the text readable while the game prepares shaders.
        warpAfter(id, 2200, function () { if (warp) { clearInterval(warp.loop); $('#warp-status-text').textContent = 'En attente de la fenêtre du jeu'; } });
      });
      warpAfter(id, WARP.absent, function () { if (wv && !warp.sawProcess && !state.busy) warpClose(); });
      warpLongStory(id);
      warpAfter(id, WARP.timeout, function () { if (!state.game && !state.busy) warpClose(); });
      if (!wv) { warpAfter(id, 8400, warpClose); return; }
      warpLaunchUntil = Date.now() + WARP.absent; send({act:'play', cinematic:true});
    } else send({act:'play'});
  }
  function warpSync() {
    if (!warp) return;
    if (state.game) { warp.sawProcess = true; warpLaunchUntil = 0; }
    if (state.pipelineWait) $('#warp-status-text').textContent = 'Préparation des pipelines';
    var count = state.pipelinePending;
    $('#warp-live-log').hidden = !(Number.isInteger(count) && count >= 0);
    if (!$('#warp-live-log').hidden) {
      var real = 'pipelines en fabrication: ' + count.toLocaleString('fr-FR') + (Number.isInteger(state.pipelineDraws) ? '   •   dessins/image: ' + state.pipelineDraws : '');
      if ($('#warp-live-line').textContent !== real) $('#warp-live-line').textContent = real;
    }
    $('#warp-engine').textContent = state.engine || 'LARP';
    var sec = Math.max(0, +state.launchSeconds || 0);
    $('#warp-elapsed').textContent = ('0' + Math.floor(sec / 60)).slice(-2) + ':' + ('0' + (sec % 60)).slice(-2);
    if (state.gameWindow && !warp.handoff) {
      var id = warp.id;
      warp.handoff = true; warpAfter(id, Math.max(0, WARP.settle - (Date.now() - warp.started)), function () { if (state.gameWindow) warpClose(); else warp.handoff = false; });
    } else if (warp.sawProcess && !state.game && !state.busy) warpClose();
  }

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
    document.body.classList.toggle('starting', !!s.busy);
    $('#pad-hint').hidden = !s.pad;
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
  window.leonidaGo = function (p) { if (p === 'compagnon') setMode('companion'); else { var a = p.split(':'); go(a[0]); if (a[1]) openTab(a[1]); if (a[0] === 'reglages' && a[1] === 'complet' && a[2] != null && /^\d+$/.test(a[2])) requestOptions(+a[2]); } };
  window.leonidaState = function (o) {
    if (o.warpAliasResult) { aliasResult(o.warpAliasResult.value, o.warpAliasResult.error); return; }
    if (o.garagePhoto) { showGaragePhoto(o.garagePhoto); return; }
    var garageChanged = o.garage && JSON.stringify(o.garage) !== JSON.stringify(state.garage);
    for (var k in o) state[k] = o[k];
    if (o.mode) setMode(o.mode); sky(); render(); warpSync();
    if (o.guideNeeded && !guidePrompted && !o.game) { guidePrompted = true; openGuide(); }
    maybeWarpAlias();
    if ((o.settings || garageChanged || o.hw || o.profiles || o.pocket || o.money || o.privacy || o.allOptions || o.benchmark || o.toast != null) && document.body.dataset.mode === 'drawer') drawBody();
  };
  if (wv) wv.addEventListener('message', function (e) { window.leonidaState(typeof e.data === 'string' ? JSON.parse(e.data) : e.data); });

  /* ---- modes : accueil, tiroir, compagnon ---- */
  function setMode(m) { document.body.dataset.mode = m; $('#drawer').setAttribute('aria-hidden', m === 'drawer' ? 'false' : 'true'); fit(); }

  var TITLES = { garage: 'Garage', machine: 'Machine', partage: 'Partage', reglages: 'Réglages' };
  var TABS = { machine: ['voir', 'comprendre', 'tester', 'fiche'], garage: ['voitures', 'iPhone', 'argent'], partage: ['rapports', 'profils'], reglages: ['image', 'jeu', 'moteur', 'sauvegardes', 'confidentialite', 'lanceur', 'complet'] };
  var LABEL = { voir: 'Voir', comprendre: 'Comprendre', tester: 'Tester', fiche: 'Fiche', voitures: 'Voitures', iPhone: 'iPhone', argent: 'Argent', rapports: 'Rapports', profils: 'Profils', image: 'Image', jeu: 'Jeu', moteur: 'Moteur', lanceur: 'Lanceur', sauvegardes: 'Sauvegardes', confidentialite: 'Confidentialité', complet: 'Toutes les options' };

  function openTab(k) {
    if (TABS[page].indexOf(k) < 0) return;
    hideGaragePhoto(); tab = k; state.toast = ''; document.body.classList.toggle('all-options-open', page === 'reglages' && tab === 'complet');
    [].forEach.call($('#tabs').children, function (x) { x.setAttribute('aria-selected', x.dataset.tab === k); });
    drawBody();
  }

  function go(p) {
    hideGaragePhoto(); page = p; state.toast = ''; document.body.classList.remove('all-options-open');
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
    var extra = group === 'moteur' ? [['engine-verify','Vérifier l’installation'], ['engine-dll','Vérifier les DLL'], ['engine-diagnostic','Diagnostic de démarrage'], ['engine-folder','Dossier du moteur'], ['engine-logs','Journaux du moteur'], ['shader-folder','Cache des shaders']] : group === 'jeu' ? [['game-menu-key','Touche du menu en jeu'], ['first-wizard','Assistant de configuration'], ['auto-config','Réglages auto pour ce PC']] : [];
    if (extra.length) h += '<div class="option-extras">' + extra.map(function (x) { return '<button class="cta ghost" data-act="' + x[0] + '">' + x[1] + '</button>'; }).join('') + '</div>';
    return h + toast();
  }

  function legacyBody() {
    return '<div class="lines">' + line('Cette page garde pour l\'instant son contenu d\'avant : <b>' + esc(LABEL[tab] || tab) + '</b>.') +
      '<button class="cta legacy" data-act="legacy" data-page="' + page + '" data-tab="' + tab + '">Ouvrir ' + esc((TITLES[page] || '').toLowerCase()) + ' (ancienne présentation)</button></div>';
  }

  var garagePreview = null, garageTarget = null;
  function hideGaragePhoto() { garageTarget = null; if (garagePreview) garagePreview.hidden = true; }
  function previewGarage(entry) {
    if (!entry || !entry.dataset.carPhoto || page !== 'garage' || tab !== 'voitures') return;
    if (garageTarget === entry) return;
    if (!garagePreview) {
      garagePreview = document.createElement('aside');
      garagePreview.className = 'garage-preview';
      garagePreview.setAttribute('role', 'status');
      document.body.appendChild(garagePreview);
    }
    garageTarget = entry;
    var box = entry.getBoundingClientRect();
    garagePreview.style.left = Math.max(12, Math.min(box.left, innerWidth - 350)) + 'px';
    garagePreview.style.top = (box.top > 225 ? box.top - 8 : box.bottom + 8) + 'px';
    garagePreview.classList.toggle('above', box.top > 225);
    garagePreview.textContent = entry.dataset.carName + ' : recherche de la capture…';
    garagePreview.hidden = false;
    send({ act: 'garage-photo', id: entry.dataset.carPhoto });
  }
  function showGaragePhoto(photo) {
    if (!garageTarget || !garagePreview || garageTarget.dataset.carPhoto !== photo.id) return;
    garagePreview.textContent = garageTarget.dataset.carName;
    if (!/^data:image\/(?:jpeg|png|webp);base64,[A-Za-z0-9+/=]+$/.test(photo.src || '')) {
      garagePreview.textContent += ' : pas encore de capture du jeu.';
      return;
    }
    var img = document.createElement('img');
    img.alt = 'Capture en jeu : ' + garageTarget.dataset.carName;
    img.addEventListener('error', function () { if (img.parentNode === garagePreview) garagePreview.textContent += ' : capture illisible.'; });
    img.src = photo.src;
    garagePreview.appendChild(img);
  }
  function garageRow(e) { return e.target.closest && e.target.closest('[data-car-photo]'); }
  document.addEventListener('mouseover', function (e) { previewGarage(garageRow(e)); });
  document.addEventListener('focusin', function (e) { previewGarage(garageRow(e)); });
  ['mouseout', 'focusout'].forEach(function (name) {
    document.addEventListener(name, function (e) {
      var row = garageRow(e);
      if (row && row === garageTarget && (!e.relatedTarget || !row.contains(e.relatedTarget))) hideGaragePhoto();
    });
  });
  function garageBody() {
    var g = state.garage; need('garage');
    if (!g) return line('Lecture de l\'état du mod…');
    var msg = g.state === 'ready' ? 'Mod prêt' : g.state === 'wait' ? 'En attente de ta partie' : 'Jeu fermé : lance la partie pour utiliser le garage';
    var h = '<p class="state ' + g.state + '">● ' + msg + '</p><div class="orders">';
    g.orders.forEach(function (o) {
      var photo = o.car && /^[a-z0-9-]+$/.test(o.photoId || '');
      if (photo) h += '<div class="garage-vehicle" data-car-photo="' + o.photoId + '" data-car-name="' + esc(o.t) + '"' + (g.state === 'ready' ? '' : ' tabindex="0"') + '>';
      h += '<button type="button" class="ord' + (o.car ? ' car' : '') + '" data-garage="' + o.n + '"' + (g.state === 'ready' ? '' : ' disabled') + '>' + esc(o.t) + '</button>';
      if (photo) h += '</div>';
    });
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
    return '<div class="lines">' + line('Interface Heure bleue. Le lanceur se réduit pendant la partie.') + line(state.hudKey ? 'Jauges dans le jeu : touche <b>' + esc(state.hudKey) + '</b> pour afficher ou masquer.' : 'Jauges dans le jeu : aucune touche disponible pour le moment.') + '<button class="cta" data-act="guide-open">Revoir le guide</button><button class="cta" data-act="warp-alias-open">Prénom ou pseudo</button></div>';
  }

  var optionSection = 0, optionRequested = -1;
  var optionSections = ['Image', 'Jeu et commandes', 'Moteur', 'Sauvegardes et espace', 'Lanceur', 'Confidentialité', 'Profils et partage', 'Jeu avancé', 'Ombres', 'Textures', 'Monde', 'Avancé', 'Contrôles'];
  function requestOptions(n) { optionSection = n; optionRequested = n; state.allOptions = null; send({ act: 'all-options', section: n }); drawBody(); }
  function allOptionsBody() {
    if (optionRequested !== optionSection) { optionRequested = optionSection; send({ act: 'all-options', section: optionSection }); }
    var h = '<div class="all-sections">' + optionSections.map(function (n, i) { return '<button data-option-section="' + (i + 1) + '" class="' + (i === optionSection ? 'selected' : '') + '">' + esc(n) + '</button>'; }).join('') + '</div>';
    var all = state.allOptions; if (!all || all.section !== optionSection) return h + line('Lecture des options…');
    if (state.game) h += line('Ferme le jeu pour modifier ces options.');
    return h + toast() + '<div class="all-rows">' + all.rows.map(function (r, i) {
      var base = ' data-option-index="' + (i + 1) + '"' + (state.game ? ' disabled' : ''), controls = '';
      if (r.labels) controls = r.labels.map(function (label, j) { return '<button' + base + ' data-choice="' + (j + 1) + '"' + (r.disabled && r.disabled[j] ? ' disabled' : '') + (j === r.current ? ' class="selected"' : '') + '>' + esc(label) + '</button>'; }).join('');
      else if (r.on != null) controls = '<button' + base + '>' + (r.on ? 'Activé' : 'Désactivé') + '</button>';
      else if (r.kind === 'gauge' && r.fraction != null) controls = '<span class="disk-meter">' + Math.round(Math.max(0, Math.min(1, r.fraction)) * 100) + ' % utilisé</span>';
      else if (r.kind === 'btn' || r.kind === 'path') controls = '<button' + base + '>' + esc(r.action) + '</button>';
      return '<div class="all-row"><div><b>' + esc(r.title) + '</b><p>' + esc(r.desc || '') + (r.value ? ' · ' + esc(r.value) : '') + '</p></div><div class="all-controls">' + controls + '</div></div>';
    }).join('') + '</div>';
  }

  var asked = {};
  function need(a) { if (!asked[a]) { asked[a] = 1; send({ act: a }); } }
  setInterval(function () { if (document.body.dataset.mode === 'drawer' && page === 'garage' && tab === 'voitures') send({ act: 'garage' }); else if (document.body.dataset.mode === 'drawer' && page === 'garage' && tab === 'argent') send({ act: 'money' }); }, 3000);

  function drawBody() {
    var s = state, b = $('#drawer-body'), h = '';
    if (page === 'machine' && tab === 'voir') {
      h += '<div class="cards">' +
        card('gpu', 'Carte', s.temp != null ? Math.round(s.temp) + ' °C' : '- °C') +
        card('ram', 'Mémoire carte', s.vram != null ? fmt1(s.vram) + ' / ' + fmt1(s.vramTotal || 8) + ' Go' : '-') +
        card('cpu', 'Processeur', s.cpu != null ? Math.round(s.cpu) + ' %' : '- %') +
        card('sh', 'Shaders', s.shaders != null ? Math.round(s.shaders) + ' %' : '- %') + '</div>';
      if (s.power === false) h += '<div class="notice">' + ICON.gauge + '<i class="sep"></i><span>L\'alimentation bride ton processeur</span><button class="cta" data-act="power">Corriger en un clic</button></div>';
      else if (s.power === true) h += '<div class="notice ok"><span>Mode d’alimentation vérifié</span></div>'; else h += '<div class="notice"><span>État de l’alimentation indisponible</span></div>';
    } else if (page === 'machine' && tab === 'fiche') h = ficheBody();
    else if (page === 'garage' && tab === 'voitures') h = garageBody();
    else if (page === 'reglages' && GROUPS[tab]) h = settingsBody(tab);
    else if (page === 'reglages' && tab === 'lanceur') h = lanceurBody();
    else if (page === 'reglages' && tab === 'complet') h = allOptionsBody();
    else if (page === 'reglages' && tab === 'sauvegardes') h = '<div class="lines">' + line('Exporte ta progression ou importe une sauvegarde. Ferme le jeu avant toute opération : l’import conserve une copie de sécurité.') + '<div class="row"><button class="cta" data-act="save-export"' + (s.game ? ' disabled' : '') + '>Exporter</button><button class="cta" data-act="save-import"' + (s.game ? ' disabled' : '') + '>Importer</button><button class="cta ghost" data-act="save-restore">Restaurer une copie</button><button class="cta ghost" data-act="save-open">Dossier des sauvegardes</button><button class="cta ghost" data-act="backups-open">Dossier des copies</button></div></div>';
    else if (page === 'reglages' && tab === 'confidentialite') {
      need('privacy'); var privacy = state.privacy;
      h = !privacy ? line('Lecture des préférences…') : '<div class="lines">' + line('Rapports automatiques après une partie : <b>' + (privacy.auto ? 'activés' : 'désactivés') + '</b>. Ils peuvent contenir matériel, réglages, FPS et erreurs.') + '<button class="cta ghost" data-act="privacy-auto-' + (privacy.auto ? 'off' : 'on') + '">' + (privacy.auto ? 'Désactiver les rapports' : 'Activer les rapports') + '</button>' + line('Journaux complets joints aux rapports : <b>' + (privacy.logs ? 'activés' : 'désactivés') + '</b>.') + '<button class="cta ghost" data-act="privacy-logs-' + (privacy.logs ? 'off' : 'on') + '">' + (privacy.logs ? 'Désactiver les journaux' : 'Activer les journaux') + '</button></div>';
    }
    else if (page === 'partage' && tab === 'rapports') h = '<div class="lines">' + line('Prépare un signalement ou une fiche de ta machine. Vérifie le contenu avant de le partager.') + '<div class="row"><button class="cta" data-act="report-problem">Signaler un problème</button><button class="cta" data-act="report-hardware">Préparer un rapport matériel</button><button class="cta ghost" data-act="report-summary">Copier le résumé</button></div></div>';
    else if (page === 'partage' && tab === 'profils') {
      need('profiles'); var profiles = state.profiles || [];
      h = '<div class="lines">' + line('Enregistre ou partage tes réglages LARP. Ferme le jeu avant de modifier un profil.') + '<div class="row"><button class="cta" data-act="profile-save">Enregistrer un profil</button><button class="cta" data-act="profile-copy">Copier le code</button><button class="cta" data-act="profile-paste">Coller un code</button></div>' + (profiles.length ? profiles.map(function (n) { return '<p><b>' + esc(n) + '</b> <button class="cta ghost" data-profile-load="' + esc(n) + '">Appliquer</button> <button class="cta ghost" data-profile-delete="' + esc(n) + '">Supprimer</button></p>'; }).join('') : line('Aucun profil enregistré.')) + '</div>';
    }
    else if (page === 'garage' && tab === 'iPhone') {
      need('pocket'); var p = state.pocket;
      if (!p) h = line('Lecture de Pocket-iOS…');
      else if (!p.compatible) h = line('Pocket-iOS est indisponible sur les cartes NVIDIA dans cette version.');
      else h = '<div class="lines">' + line('Pocket-iOS : ' + (p.installed ? (p.enabled ? 'activé' : 'désactivé') : 'non installé') + '. iPhone virtuel : ' + (p.ready ? 'prêt' : 'à créer') + (p.status ? ' — ' + esc(p.status) : '') + '.') + '<div class="row">' + (!p.installed ? '<button class="cta" data-act="pocket-install">Installer Pocket-iOS</button>' : '<button class="cta" data-act="pocket-toggle">' + (p.enabled ? 'Désactiver' : 'Activer') + '</button><button class="cta" data-act="pocket-create">' + (p.busy ? 'Annuler la création' : 'Créer l’iPhone') + '</button><button class="cta ghost" data-act="pocket-select">Choisir un iPhone existant</button><button class="cta ghost" data-act="pocket-add">Ajouter une app IPA</button><button class="cta ghost" data-act="pocket-remove">Retirer une app</button><button class="cta ghost" data-act="pocket-address">Copier l’adresse du garage</button>') + '</div></div>';
    }
    else if (page === 'machine' && tab === 'comprendre') {
      need('hw'); var x = state.hw; h = !x ? line('Lecture de la machine…') : '<div class="lines">' + line('<b>Carte graphique :</b> ' + esc(x.gpu) + ' — elle calcule les images ; sa mémoire stocke notamment les textures.') + line('<b>Processeur :</b> ' + esc(x.cpu) + ' — il prépare les tâches du jeu.') + line('<b>Mémoire vive :</b> ' + esc(x.ramGb) + ' Go — elle accueille les données utilisées par Windows et le jeu.') + line('<b>Resizable BAR :</b> ' + esc(x.rebar) + ' — permet au processeur d’accéder à une plage plus large de mémoire graphique lorsque le matériel le prend en charge.') + '</div>';
    }
    else if (page === 'machine' && tab === 'tester') {
      var r = state.benchmark; h = '<div class="lines">' + line('Test local du processeur et de la mémoire. Lance-le hors jeu ; le score est relatif à la machine de référence du lanceur et ne prédit pas les FPS.') + '<button class="cta" data-act="benchmark"' + (state.game ? ' disabled' : '') + '>Tester ce PC</button>' + (r ? (r.error ? line(esc(r.error)) : line('Score : <b>' + esc(r.score) + '</b> / 100 de référence · Un cœur : ' + fmt1(r.single) + ' M opérations/s · Tous les cœurs : ' + fmt1(r.multi) + ' M opérations/s · Copie mémoire : ' + fmt1(r.copy) + ' Go/s')) : '') + '</div>';
    }

    else if (page === 'garage' && tab === 'argent') {
      need('money'); var money = state.money;
      if (!money) h = line('Lecture de l’état du mod…');
      else {
        var balance = money.balances.length === 3 ? 'Poche : ' + money.balances[0].toLocaleString('fr-FR') + ' $ · Banque : ' + money.balances[1].toLocaleString('fr-FR') + ' $ · Coffre : ' + money.balances[2].toLocaleString('fr-FR') + ' $' : 'Soldes indisponibles';
        var status = money.state === 'closed' ? 'Lance une partie pour utiliser cette fonction.' : money.state === 'wait' ? 'En attente du mod.' : money.available ? 'Mod prêt.' : 'La fonction argent est indisponible dans ce mod.';
        h = '<div class="lines">' + line(esc(balance)) + line(esc(status)) + '<div class="row">' + [1000, 5000, 10000, 20000].map(function (n) { return '<button class="cta" data-money="' + n + '"' + (money.available ? '' : ' disabled') + '>+ ' + n.toLocaleString('fr-FR') + ' $</button>'; }).join('') + '</div>' + toast() + '</div>';
      }
    }
    else h = line('Cette fonction est en cours d’intégration.');
    b.innerHTML = h;
  }

  /* ---- clics ---- */
  document.addEventListener('click', function (e) {
    var t = e.target.closest('button, li'); if (!t) return;
    if (t.dataset.page && t.classList.contains('dk')) { go(page === t.dataset.page && page !== 'jouer' ? 'jouer' : t.dataset.page); return; }
    if (t.parentNode.id === 'tabs') { openTab(t.dataset.tab); return; }
    if (t.dataset.profileLoad || t.dataset.profileDelete) { send({ act: t.dataset.profileLoad ? 'profile-load' : 'profile-delete', name: t.dataset.profileLoad || t.dataset.profileDelete }); return; }
    if (t.dataset.set) { send({ act: 'set', key: t.dataset.set, value: t.dataset.val }); return; }
    if (t.dataset.optionSection) { requestOptions(+t.dataset.optionSection - 1); return; }
    if (t.dataset.optionIndex) { var ix = +t.dataset.optionIndex - 1; if (optionSection === 6 && (ix === 1 || ix === 2)) { go('partage'); openTab('profils'); return; } var row = state.allOptions.rows[ix], msg = { act: 'option-change', section: optionSection, index: ix, title: row.title }; if (t.dataset.choice) msg.choice = +t.dataset.choice - 1; send(msg); return; }
    if (t.dataset.money) { send({ act: 'money', amount: +t.dataset.money }); return; }
    if (t.dataset.garage) { send({ act: 'garage', n: +t.dataset.garage }); return; }
    if (t.dataset.chip) { send({ act: 'chip', chip: t.dataset.chip, dir: e.shiftKey ? -1 : 1 }); return; }
    if (t.dataset.act === 'play') { requestPlay(); return; }
    if (t.dataset.act === 'warp-alias-open') { openWarpAlias(false); return; }
    if (t.dataset.act === 'guide-open') { openGuide(); return; }
    if (t.dataset.act === 'benchmark') { state.benchmark = null; t.disabled = true; t.textContent = 'Test en cours…'; send({ act: 'benchmark' }); return; }
    if (t.dataset.act === 'legacy') { send({ act: 'legacy', page: t.dataset.page, tab: t.dataset.tab }); return; }
    if (t.dataset.act) { send({ act: t.dataset.act }); }
  });

  /* ---- clavier et manette (la manette arrive du C# sous forme de touches) ---- */
  var chipFocus = null;
  addEventListener('keydown', function (e) {
    if (!$('#warp-alias').hidden) {
      if (e.key === 'Escape') { e.preventDefault(); dismissWarpAlias(); }
      else if (e.key === 'Tab') {
        var fields = aliasButtons(), current = fields.indexOf(document.activeElement);
        e.preventDefault(); fields[(current + (e.shiftKey ? -1 : 1) + fields.length) % fields.length].focus();
      }
      return;
    }
    if (!$('#welcome-guide').hidden) {
      if (e.key === 'Escape') { e.preventDefault(); closeGuide(); }
      else if (e.key === 'Tab') {
        var buttons = guideButtons(), at = buttons.indexOf(document.activeElement);
        e.preventDefault(); buttons[(at < 0 ? (e.shiftKey ? buttons.length - 1 : 0) : (at + (e.shiftKey ? -1 : 1) + buttons.length) % buttons.length)].focus();
      }
      return;
    }
    if (warp) { if (e.key === 'Escape') { e.preventDefault(); warpSkip(); } return; }
    var pal = $('#palette');
    if (e.key === '/' && pal.hidden && document.activeElement.tagName !== 'INPUT') { e.preventDefault(); openPalette(); return; }
    if (e.key === 'Escape') { if (garageTarget) { hideGaragePhoto(); return; } if (!pal.hidden) { pal.hidden = true; return; } if (document.body.dataset.mode === 'drawer') { go('jouer'); return; } }
    if (document.activeElement.tagName === 'INPUT') return;
    if (e.key === 'Enter' && document.body.dataset.mode === 'home' && !document.activeElement.closest('button')) { requestPlay(); return; }
    var chip = document.activeElement.closest && document.activeElement.closest('.chip');
    if (chip && (e.key === 'ArrowLeft' || e.key === 'ArrowRight')) { e.preventDefault(); send({ act: 'chip', chip: chip.dataset.chip, dir: e.key === 'ArrowLeft' ? -1 : 1 }); }
    var dks = [].slice.call(document.querySelectorAll('.dk')), i = dks.indexOf(document.activeElement);
    if (i >= 0 && (e.key === 'ArrowLeft' || e.key === 'ArrowRight')) { e.preventDefault(); dks[(i + (e.key === 'ArrowRight' ? 1 : dks.length - 1)) % dks.length].focus(); }
  });

  // Navigation XInput : seules les commandes reçues du lanceur actif sont utilisées.
  window.leonidaPad = function (key) {
    if (!$('#warp-alias').hidden) {
      var nav = aliasButtons(), atAlias = nav.indexOf(document.activeElement);
      if (key === 'back') dismissWarpAlias();
      else if (key === 'accept' && atAlias > 0) nav[atAlias].click();
      else if (['up','down','right','left','previous','next'].indexOf(key) >= 0) {
        var moveAlias = ['up','left','previous'].indexOf(key) >= 0 ? -1 : 1;
        nav[(atAlias + moveAlias + nav.length) % nav.length].focus();
      }
      return;
    }
    if (!$('#welcome-guide').hidden) {
      var steps = guideButtons(), pos = steps.indexOf(document.activeElement);
      if (key === 'back') closeGuide();
      else if (key === 'accept') (pos < 0 ? $('#guide-next') : steps[pos]).click();
      else if (['up', 'down', 'left', 'right', 'previous', 'next'].indexOf(key) >= 0) {
        var move = ['up', 'left', 'previous'].indexOf(key) >= 0 ? -1 : 1;
        steps[pos < 0 ? 0 : (pos + move + steps.length) % steps.length].focus();
      }
      return;
    }
    if (warp) { if (key === 'back') warpSkip(); return; }
    if (key === 'search') { openPalette(); return; }
    if (key === 'play') { requestPlay(); return; }
    if (key === 'back') { if (!$('#palette').hidden) $('#palette').hidden = true; else if (document.body.dataset.mode === 'drawer') go('jouer'); return; }
    if (key === 'previous' || key === 'next') {
      var pages = ['jouer', 'garage', 'machine', 'partage', 'reglages'];
      var i = Math.max(0, pages.indexOf(page)); go(pages[(i + (key === 'next' ? 1 : pages.length - 1)) % pages.length]); return;
    }
    var scope = document.body.dataset.mode === 'drawer' ? $('#drawer') : $('#stage');
    var buttons = [].slice.call(scope.querySelectorAll('button:not([disabled])')).filter(function (b) { return b.offsetParent !== null; });
    var at = buttons.indexOf(document.activeElement);
    if (key === 'accept') { if (at >= 0) buttons[at].click(); else if (document.body.dataset.mode === 'home') requestPlay(); else if (buttons.length) buttons[0].focus(); return; }
    if (buttons.length && ['up', 'down', 'left', 'right'].indexOf(key) >= 0) {
      var delta = key === 'up' || key === 'left' ? -1 : 1;
      buttons[(at < 0 ? 0 : (at + delta + buttons.length) % buttons.length)].focus();
    }
  };

  /* Guide intégré, affiché une fois puis accessible depuis Réglages. */

  var aliasReturn = null, aliasInitial = false, aliasSeen = false, aliasWaiting = false;
  function aliasGlyph(value) {
    var glyphs = ['✦','◈','☾','⌁','✺','◇'], hash = 0;
    for (var i = 0; i < value.length; i++) hash = (Math.imul(hash, 31) + value.charCodeAt(i)) >>> 0;
    return glyphs[hash % glyphs.length];
  }
  function aliasButtons() { return [$('#warp-alias-input'), $('#warp-alias-later'), $('#warp-alias-save')]; }
  function aliasPreview() {
    var candidate = $('#warp-alias-input').value.trim();
    $('#warp-alias-glyph').textContent = candidate ? aliasGlyph(candidate) : '✦';
  }
  function openWarpAlias(initial) {
    aliasInitial = initial; aliasSeen = aliasSeen || initial; aliasWaiting = false; aliasReturn = document.activeElement;
    $('#warp-alias-input').value = state.warpAlias || '';
    $('#warp-alias-later').textContent = initial ? 'Passer' : 'Annuler';
    $('#warp-alias-error').textContent = '';
    $('#warp-alias').hidden = false; $('#warp-alias-save').disabled = false; aliasPreview();
    $('#warp-alias-input').focus();
  }
  function maybeWarpAlias() {
    if (state.warpAliasNeeded && !aliasSeen && !state.game && !state.busy && !warp &&
        document.body.dataset.mode === 'home' && $('#welcome-guide').hidden && $('#warp-alias').hidden) openWarpAlias(true);
  }
  function closeWarpAlias() {
    $('#warp-alias').hidden = true; aliasWaiting = false;
    $('#warp-alias-save').disabled = false;
    if (aliasReturn && aliasReturn.focus) aliasReturn.focus();
    aliasReturn = null;
  }
  function aliasResult(value, error) {
    aliasWaiting = false; $('#warp-alias-save').disabled = false;
    if (error) { $('#warp-alias-error').textContent = error; return; }
    state.warpAlias = value; state.warpAliasNeeded = false; closeWarpAlias();
  }
  function saveWarpAlias(value) {
    if (aliasWaiting) return;
    value = value.trim().normalize('NFC');
    if (value && (value.length > 24 || !/^[\p{L}\p{M}\p{N} _.'’\-]+$/u.test(value) || !/[\p{L}\p{N}]/u.test(value))) {
      $('#warp-alias-error').textContent = '24 caractères maximum : lettres, chiffres, espaces, points, tirets ou apostrophes.'; return;
    }
    if (!wv) { aliasResult(value, null); return; }
    aliasWaiting = true; $('#warp-alias-save').disabled = true;
    send({act:'warp-alias-save', value:value});
  }
  function dismissWarpAlias() {
    if (aliasWaiting) return;
    if (aliasInitial) saveWarpAlias(''); else closeWarpAlias();
  }
  $('#warp-alias-input').addEventListener('input', aliasPreview);
  $('#warp-alias-form').addEventListener('submit', function (e) { e.preventDefault(); saveWarpAlias($('#warp-alias-input').value); });
  $('#warp-alias-later').addEventListener('click', dismissWarpAlias);

  var guidePrompted = false, guidePage = 0, guideReturn = null;
  function guideButtons() { return [$('#guide-skip'), $('#guide-back'), $('#guide-next')].filter(function (b) { return !b.hidden; }); }
  var guideSlides = [
    { k: 'BIENVENUE À LEONIDA', title: 'Prêt pour la nuit ?', text: 'Découvre ton lanceur en quelques étapes et retrouve rapidement toutes les fonctions.', items: ['Jouer', 'Garage', 'Machine', 'Partage', 'Réglages'] },
    { k: '01 / JOUER', title: 'Une partie en un clic', text: 'Depuis l’accueil, lance ta partie et retrouve les réglages essentiels juste en dessous.', items: ['Moteur', 'Qualité d’image', 'Limite de FPS'] },
    { k: '02 / GARAGE', title: 'Tout pour ta partie', text: 'Retrouve les véhicules, l’argent et l’iPhone virtuel. Certaines commandes demandent une partie chargée et un mod prêt.', items: ['Voitures', 'iPhone', 'Argent'] },
    { k: '03 / MACHINE', title: 'Comprends ton PC', text: 'Consulte ta configuration, les mesures disponibles et le test processeur et mémoire.', items: ['Voir', 'Comprendre', 'Tester', 'Fiche'] },
    { k: '04 / PARTAGE', title: 'Garde tes réglages', text: 'Enregistre ou partage un profil et prépare un rapport pour demander de l’aide.', items: ['Rapports', 'Profils'] },
    { k: '05 / RÉGLAGES', title: 'À ta façon', text: 'Ajuste l’image, le jeu et le moteur. Retrouve aussi tes sauvegardes et les options de confidentialité.', items: ['Image', 'Jeu', 'Moteur', 'Sauvegardes', 'Confidentialité'] },
    { k: 'TU ES PRÊT', title: 'À toi de jouer.', text: 'Appuie sur / pour rechercher un réglage. Tu peux revoir ce guide dans Réglages > Lanceur.', items: ['Recherche rapide', 'Guide toujours disponible'] }
  ];
  function drawGuide() {
    var x = guideSlides[guidePage];
    $('#guide-step').textContent = x.k; $('#guide-title').textContent = x.title; $('#guide-text').textContent = x.text;
    $('#guide-visual').innerHTML = x.items.map(function (item) { return '<span>' + esc(item) + '</span>'; }).join('');
    $('#guide-dots').innerHTML = guideSlides.map(function (_, i) { return '<i' + (i === guidePage ? ' class="active"' : '') + '></i>'; }).join('');
    $('#guide-back').hidden = guidePage === 0; $('#guide-next').textContent = guidePage === guideSlides.length - 1 ? 'Commencer' : 'Suivant';
  }
  function openGuide() { if ($('#welcome-guide').hidden) guideReturn = document.activeElement; guidePage = 0; drawGuide(); $('#welcome-guide').hidden = false; $('#guide-next').focus(); }
  function closeGuide() { $('#welcome-guide').hidden = true; send({ act: 'guide-done' }); if (guideReturn && guideReturn.focus) guideReturn.focus(); guideReturn = null; maybeWarpAlias(); }
  $('#guide-next').addEventListener('click', function () { if (guidePage === guideSlides.length - 1) closeGuide(); else { guidePage++; drawGuide(); } });
  $('#guide-back').addEventListener('click', function () { if (guidePage > 0) { guidePage--; drawGuide(); } });
  $('#guide-skip').addEventListener('click', closeGuide);

  /* ---- recherche d'un réglage ---- */
  var index = [];
  function openPalette() { var p = $('#palette'); p.hidden = false; send({ act: 'index' }); $('#palette-q').value = ''; fillPalette(''); $('#palette-q').focus(); }
  function searchText(s) { return (s || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase(); }
  function searchGroup(k) { for (var g in GROUPS) if (GROUPS[g].indexOf(k) >= 0) return g; return null; }
  function fillPalette(q) {
    var ul = $('#palette-r'); ul.innerHTML = ''; q = searchText(q);
    index.filter(function (x) { return (searchGroup(x.k) || typeof x.section === 'number') && (!q || searchText(x.t).indexOf(q) >= 0 || searchText(x.g).indexOf(q) >= 0); }).slice(0, 12).forEach(function (x) {
      var li = document.createElement('li'), sm = document.createElement('small'); li.textContent = x.t; sm.textContent = x.g || ''; li.appendChild(sm); li.onclick = function () { $('#palette').hidden = true; var group = searchGroup(x.k); go('reglages'); if (group) openTab(group); else { openTab('complet'); if (optionSection !== x.section) requestOptions(x.section); } }; ul.appendChild(li);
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
    if (q.has('warp')) {
      state.game = false;
      requestPlay();
      if (q.get('warp') === 'active') {
        document.documentElement.style.setProperty('--demo-arch','1');
        var previewStyle = document.createElement('style');
        previewStyle.textContent = 'body #warp-arch path{animation:none!important;opacity:.87}';
        document.head.appendChild(previewStyle);
      }
    }
    if (q.get('mode')) setMode(q.get('mode'));
    if (q.get('page')) go(q.get('page'));
    if (q.get('sky')) document.body.dataset.sky = q.get('sky');
    window.leonidaIndex([{ t: 'Limite de FPS', g: 'Jeu', k: 'frame_rate' }, { t: 'Upscaler', g: 'Image', k: 'upscaler' }]);
  } else send({ act: 'ready' });
})();
