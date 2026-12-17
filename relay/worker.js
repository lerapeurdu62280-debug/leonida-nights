// Leonida Nights : le relais des rapports. Le lanceur envoie un rapport (POST /report, JSON) ; le relais crée
// l'issue sur github.com/lerapeurdu62280-debug/leonida-nights avec la clé GITHUB_TOKEN, qui ne quitte jamais
// Cloudflare (wrangler secret put GITHUB_TOKEN). Une clé fine, limitée aux issues de ce seul dépôt.
// Contre les abus : par jour et par adresse IP, 20 rapports de plantage ou de problème et 3 de matériel (un testeur
// actif atteignait l'ancienne limite de 5 en tout, 02/12/2026) ; 2000 par jour en tout (KV LIMITS), taille bornée,
// aucune mention @ ni lien d'image, titre et étiquettes fixés ici et pas par le client.
const REPO = 'lerapeurdu62280-debug/leonida-nights';
const PER_IP = { problem: 100, crash: 100, hardware: 10 }, PER_DAY = 2000, MAX_BYTES = 60000;

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    if (request.method !== 'POST' || url.pathname !== '/report') return json({ error: 'not found' }, 404);
    if (request.headers.get('X-Leonida-Nights') !== '1') return json({ error: 'refused' }, 403);
    const raw = await request.text();
    if (raw.length > MAX_BYTES) return json({ error: 'too large' }, 413);
    let r;
    try { r = JSON.parse(raw); } catch { return json({ error: 'bad json' }, 400); }
    const kind = r.kind === 'hardware' ? 'hardware' : r.kind === 'crash' ? 'crash' : 'problem';

    // Limites du jour (UTC).
    const day = new Date().toISOString().slice(0, 10);
    const ip = request.headers.get('CF-Connecting-IP') || 'unknown';
    // Le matériel a son propre compteur ; plantages et problèmes partagent le leur.
    const ipKey = `ip:${day}:${kind === 'hardware' ? 'hw' : 'bug'}:${ip}`, allKey = `all:${day}`;
    const [ipN, allN] = await Promise.all([env.LIMITS.get(ipKey), env.LIMITS.get(allKey)]);
    if (Number(ipN || 0) >= PER_IP[kind] || Number(allN || 0) >= PER_DAY) return json({ error: 'limit' }, 429);
    await Promise.all([
      env.LIMITS.put(ipKey, String(Number(ipN || 0) + 1), { expirationTtl: 172800 }),
      env.LIMITS.put(allKey, String(Number(allN || 0) + 1), { expirationTtl: 172800 }),
    ]);

    const said = clean(r.said, 300).replace(/[\r\n]+/g, ' ');
    const gpu = clean(r.gpu, 80), cpu = clean(r.cpu, 80), engine = clean(r.engine, 60);
    const version = /^[0-9]+\.[0-9]+\.[0-9]+$/.test(String(r.version)) ? r.version : '?';
    const title = (kind === 'hardware' ? `[matériel] ${gpu} · ${cpu}`
      : kind === 'crash' ? `[auto] ${engine} s'est arrêté · ${gpu}`
      : `[rapport] ${said || engine}`).slice(0, 120);
    let body = `Envoyé automatiquement par Leonida Nights v${version} (le joueur a accepté l'envoi des rapports).\n\n`;
    // Tout ce que le client envoie reste en texte brut (blocs de code) : ni lien, ni HTML, ni mise en forme.
    if (said) body += '```text\n' + said + '\n```\n';
    body += '```text\n' + clean(r.summary, 6000) + '\n```\n';
    for (const log of Array.isArray(r.logs) ? r.logs.slice(0, 6) : []) {
      body += `\n<details><summary>${clean(log.name, 80).replace(/[^A-Za-z0-9._ -]/g, '_')}</summary>\n\n\`\`\`text\n${clean(log.text, 12000)}\n\`\`\`\n</details>\n`;
    }
    const labels = kind === 'hardware' ? ['matériel'] : kind === 'crash' ? ['bug', 'game'] : ['bug'];

    const gh = await fetch(`https://api.github.com/repos/${REPO}/issues`, {
      method: 'POST',
      headers: {
        Authorization: `Bearer ${env.GITHUB_TOKEN}`,
        Accept: 'application/vnd.github+json',
        'User-Agent': 'leonida-nights-relay',
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({ title, body: body.slice(0, 64000), labels }),
    });
    if (!gh.ok) return json({ error: 'github ' + gh.status }, 502);
    const issue = await gh.json();
    // Verrouillé dès la création : personne ne peut y glisser un commentaire (un robot y collait une commande `iex (irm …)`).
    try {
      await fetch(`https://api.github.com/repos/${REPO}/issues/${issue.number}/lock`, {
        method: 'PUT',
        headers: { Authorization: `Bearer ${env.GITHUB_TOKEN}`, Accept: 'application/vnd.github+json', 'User-Agent': 'leonida-nights-relay', 'Content-Type': 'application/json' },
        body: JSON.stringify({ lock_reason: 'resolved' }),
      });
    } catch { /* le ticket existe : le verrou est un plus */ }
    return json({ n: issue.number, issue: issue.html_url });
  },
};

// shortcut: compteurs KV non atomiques (deux rapports simultanés peuvent compter 1) ; passer à un Durable Object si les limites sont contournées.
// Texte brut, borné, sans mention @ (personne n'est notifié), sans image distante ni balise de fin de bloc.
function clean(v, max) {
  return String(v ?? '')
    .replace(/[\u0000-\u0008\u000B\u000C\u000E-\u001F]/g, '')
    .replace(/@/g, '@​')
    .replace(/```/g, "'''")
    .replace(/(remote_token\s*=\s*)\S+/gi, '$1<masqué>')
    .replace(/([?&]k=)[0-9a-f]{16,}/gi, '$1<masqué>')
    .replace(/!\[/g, '[')
    .slice(0, max);
}

function json(o, status = 200) {
  return new Response(JSON.stringify(o), { status, headers: { 'Content-Type': 'application/json' } });
}
