// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde
// Take3 - Tour guiado (usado pelo painel e embutido em cada relatório). Criado por Takeo.
// Uso: Take3Tour.iniciar(passos, { aoFechar(concluiu) }). Cada passo: { s: "seletor", t: "Título", x: "Texto (HTML)", antes: fn }.
// Sem "s" o passo aparece no centro. Usa as variáveis de cor da página (--panel, --ink, --mute, --line, --acc, --acc2).
(function () {
  var CSS = '#t3t{position:fixed;inset:0;z-index:100000;display:none}' +
    '#t3t .bq{position:fixed;inset:0;background:transparent}' +
    '#t3t .hl{position:fixed;border-radius:14px;pointer-events:none;border:3px solid #fff;' +
    'box-shadow:0 0 0 3px var(--acc2,#7b6cff),0 0 0 6px rgba(255,255,255,.85),0 0 0 9999px rgba(6,10,24,.74);animation:t3pulso 1.8s ease-in-out infinite}' +
    '@keyframes t3pulso{50%{box-shadow:0 0 0 3px var(--acc2,#7b6cff),0 0 0 10px rgba(255,255,255,.35),0 0 0 9999px rgba(6,10,24,.74)}}' +
    '#t3t .pop{position:fixed;width:380px;max-width:calc(100vw - 24px);box-sizing:border-box;background:var(--panel,#fff);color:var(--ink,#18212f);' +
    'border-radius:16px;padding:18px;box-shadow:0 18px 50px rgba(0,0,0,.45);border:1px solid var(--line,#dde3ec);font:14px/1.5 "Segoe UI",system-ui,sans-serif}' +
    '#t3t .pop *{box-sizing:border-box}' +
    '#t3t .num{font-size:11.5px;color:var(--acc,#2f6df6);font-weight:700;text-transform:uppercase;letter-spacing:.08em;margin-bottom:4px}' +
    '#t3t h4{margin:0 0 6px;font-size:16px}#t3t p{margin:0;color:var(--mute,#5b6678);font-size:13.5px}#t3t p b{color:var(--ink,#18212f)}' +
    '#t3t .pts{display:flex;flex-wrap:wrap;gap:5px;margin:14px 0 12px}#t3t .pts i{width:7px;height:7px;border-radius:50%;background:var(--line,#dde3ec)}' +
    '#t3t .pts i.on{background:var(--acc,#2f6df6);width:18px;border-radius:5px}' +
    '#t3t .bts{display:flex;align-items:center;gap:8px}#t3t .bts .sp{flex:1}' +
    '#t3t button{font:inherit;cursor:pointer;border-radius:10px;border:1px solid var(--line,#dde3ec);background:var(--panel,#fff);color:var(--ink,#18212f);padding:6px 14px;font-weight:600;font-size:13px;white-space:nowrap}' +
    '#t3t button:hover{border-color:var(--acc,#2f6df6)}' +
    '#t3t button.pri{background:linear-gradient(135deg,var(--acc,#2f6df6),var(--acc2,#7b6cff));border-color:transparent;color:#fff}' +
    '#t3t button.pular{border:0;background:none;color:var(--mute,#5b6678);text-decoration:underline;padding:6px 4px;font-weight:400}' +
    '@media (prefers-reduced-motion:reduce){#t3t .hl{animation:none}}';
  var raiz, hl, pop, passos, i, opc, alvo, lado, raf, ult = '', ocupado = false;

  function montar() {
    if (raiz) return;
    var st = document.createElement('style'); st.textContent = CSS; document.head.appendChild(st);
    raiz = document.createElement('div'); raiz.id = 't3t';
    raiz.innerHTML = '<div class="bq"></div><div class="hl"></div><div class="pop" role="dialog" aria-modal="true" aria-live="polite"></div>';
    document.body.appendChild(raiz);
    hl = raiz.querySelector('.hl'); pop = raiz.querySelector('.pop');
    raiz.querySelector('.bq').addEventListener('click', function (e) { e.stopPropagation(); });
    document.addEventListener('keydown', function (e) {
      if (!aberto()) return;
      if (e.key === 'Escape') fechar(false);
      else if (e.key === 'ArrowRight' || e.key === 'Enter') { if (e.target.tagName !== 'BUTTON' || e.key !== 'Enter') { e.preventDefault(); proximo(); } }
      else if (e.key === 'ArrowLeft') { e.preventDefault(); anterior(); }
    }, true);
  }
  function aberto() { return raiz && raiz.style.display === 'block'; }
  function visivel(el) { return el && el.getClientRects().length > 0; }
  function quadro() { return new Promise(function (r) { requestAnimationFrame(function () { requestAnimationFrame(r); }); }); }

  function iniciar(lista, o) { montar(); passos = lista; opc = o || {}; i = 0; raiz.style.display = 'block'; ult = ''; mostrar(1); loop(); }
  function fechar(ok) { if (!aberto()) return; raiz.style.display = 'none'; cancelAnimationFrame(raf); if (opc.aoFechar) opc.aoFechar(!!ok); }
  function proximo() { if (ocupado) return; if (i >= passos.length - 1) fechar(true); else { i++; mostrar(1); } }
  function anterior() { if (ocupado || i === 0) return; i--; mostrar(-1); }

  async function mostrar(dir) {
    ocupado = true;
    var p = passos[i];
    if (p.antes) p.antes();
    await quadro();
    alvo = p.s ? document.querySelector(p.s) : null;
    if (p.s && !visivel(alvo)) { ocupado = false; i += dir; if (i < 0 || i >= passos.length) return fechar(i >= passos.length); return mostrar(dir); }
    var ultimo = i === passos.length - 1, pts = '';
    for (var k = 0; k < passos.length; k++) pts += '<i class="' + (k === i ? 'on' : '') + '"></i>';
    pop.innerHTML = '<div class="num">Passo ' + (i + 1) + ' de ' + passos.length + '</div><h4>' + p.t + '</h4><p>' + p.x + '</p><div class="pts">' + pts + '</div>' +
      '<div class="bts">' + (ultimo ? '' : '<button class="pular" data-a="pular">Pular</button>') + '<span class="sp"></span>' +
      (i > 0 ? '<button data-a="ant">Anterior</button>' : '') + '<button class="pri" data-a="prox">' + (ultimo ? 'Concluir' : i === 0 ? 'Começar' : 'Próximo') + '</button></div>';
    pop.querySelectorAll('button').forEach(function (b) {
      b.onclick = function () { var a = b.getAttribute('data-a'); if (a === 'prox') proximo(); else if (a === 'ant') anterior(); else fechar(false); };
    });
    if (alvo) { alvo.scrollIntoView({ block: 'center', behavior: 'auto' }); await quadro(); }
    lado = escolherLado();
    ult = ''; posicionar();
    ocupado = false;
    var bp = pop.querySelector('[data-a=prox]'); if (bp) bp.focus({ preventScroll: true });
  }

  function escolherLado() {
    if (!alvo) return 'centro';
    var r = alvo.getBoundingClientRect(), W = innerWidth, H = innerHeight, pw = pop.offsetWidth, ph = pop.offsetHeight, m = 26;
    var cab = { direita: r.right + m + pw + 12 <= W, esquerda: r.left - m - pw - 12 >= 0, baixo: r.bottom + m + ph + 12 <= H, cima: r.top - m - ph - 12 >= 0 };
    var ordem = r.width > W * 0.55 ? ['baixo', 'cima', 'direita', 'esquerda'] : ['direita', 'esquerda', 'baixo', 'cima'];
    for (var k = 0; k < ordem.length; k++) if (cab[ordem[k]]) return ordem[k];
    return 'dentro';
  }

  function posicionar() {
    var W = innerWidth, H = innerHeight, pw = pop.offsetWidth, ph = pop.offsetHeight, m = 8, x, y;
    if (!alvo) {
      hl.style.cssText = 'left:50%;top:50%;width:0;height:0;border-width:0;animation:none;box-shadow:0 0 0 9999px rgba(6,10,24,.74)';
      x = (W - pw) / 2; y = (H - ph) / 2;
    } else {
      var r = alvo.getBoundingClientRect();
      hl.style.cssText = 'left:' + (r.left - m) + 'px;top:' + (r.top - m) + 'px;width:' + (r.width + 2 * m) + 'px;height:' + (r.height + 2 * m) + 'px';
      var g = m + 18;
      if (lado === 'direita') { x = r.right + g; y = r.top; }
      else if (lado === 'esquerda') { x = r.left - g - pw; y = r.top; }
      else if (lado === 'baixo') { x = r.left; y = r.bottom + g; }
      else if (lado === 'cima') { x = r.left; y = r.top - g - ph; }
      else { x = W - pw - 16; y = H - ph - 16; }
    }
    x = Math.min(Math.max(12, x), Math.max(12, W - pw - 12));
    y = Math.min(Math.max(12, y), Math.max(12, H - ph - 12));
    pop.style.left = x + 'px'; pop.style.top = y + 'px';
  }

  // Acompanha rolagem, redimensionamento e mudanças de layout: o destaque nunca perde o alvo.
  function loop() {
    if (!aberto()) return;
    if (!ocupado) {
      var r = alvo ? alvo.getBoundingClientRect() : { left: 0, top: 0, width: 0, height: 0 };
      var k = [r.left, r.top, r.width, r.height, innerWidth, innerHeight, pop.offsetHeight].join();
      if (k !== ult) { ult = k; posicionar(); }
    }
    raf = requestAnimationFrame(loop);
  }

  window.Take3Tour = { iniciar: iniciar, fechar: function () { fechar(false); } };
})();
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
