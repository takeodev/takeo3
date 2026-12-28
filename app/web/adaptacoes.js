// Take3 - lista de adaptacoes a conferir, usada na tela Conferir Adaptacoes e no comparador. Criado por Takeo.
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde
(function(){
const css=`.adg{border:1px solid var(--line);border-radius:12px;margin-top:10px;background:var(--panel)}
.adg>summary{cursor:pointer;padding:9px 12px;display:flex;gap:10px;align-items:center;list-style:none;font-size:13px}.adg>summary::-webkit-details-marker{display:none}
.adg>summary:before{content:"▸";color:var(--mute);width:10px}.adg[open]>summary:before{content:"▾"}
.adg>summary span{flex:1;min-width:0;color:var(--mute)}.adg>summary b{white-space:nowrap}.adg>summary em{font-style:normal;color:var(--mute);white-space:nowrap}
.adg .bt{padding:3px 10px;font-size:12px}
.adi{display:grid;grid-template-columns:minmax(0,1fr) 190px;gap:8px 14px;padding:10px 12px;border-top:1px solid var(--line)}
.adi.ok .adc{opacity:.45}.so-pend .adi.ok{display:none}
.adc pre{margin:0;max-height:220px;overflow:auto;font:12.5px/19px Consolas,"Cascadia Mono",monospace;tab-size:4;border-radius:8px;padding:4px 10px}
.adc pre.b{background:rgba(214,69,69,.12)}.adc pre.d{background:rgba(31,138,91,.14);margin-top:3px}.adc pre i{font-style:normal;color:var(--mute)}
.adc pre s{text-decoration:none;user-select:none;color:var(--mute);display:inline-block;width:58px;font:11px "Segoe UI",system-ui,sans-serif}
.adc p{margin:5px 0 0;font-size:13px}.adl{display:flex;flex-wrap:wrap;gap:4px;margin-top:6px}
.adl button{border:1px solid var(--line);background:var(--panel2);color:var(--ink);border-radius:7px;padding:1px 8px;font-size:12px;cursor:pointer}.adl button:hover{border-color:var(--acc)}
.ada{display:flex;flex-direction:column;gap:6px}.ada .bt{width:100%;justify-content:center;padding:4px 8px;font-size:12.5px}.ada .bt.on{background:var(--ok);border-color:var(--ok);color:#fff}
@media (max-width:760px){.adi{grid-template-columns:1fr}.adg>summary span{display:none}}`;
const TIPOS={valor:['Valor Fixo Trocado','Só um texto ou número mudou na linha.'],
  repetida:['Atribuição Repetida','A mesma atribuição em linhas seguidas: uma delas pode ter sido outra coisa.'],
  diferente:['Conversão Diferente das Demais','O mesmo termo da base virou uma coisa na maioria das vezes e outra aqui.'],
  comentado:['Código Comentado','Estava ativo na base e virou comentário.'],
  outro:['Demais Diferenças','Sem alerta: o destino difere da base e a origem não mexeu.']};
const esc=s=>String(s??'').replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;');
const cod=(c,rot,l)=>'<pre class="'+c+'" tabindex="0">'+(l.length?l.map((t,i)=>'<s>'+(i?'':rot)+'</s>'+(esc(t)||' ')).join('\n'):'<s>'+rot+'</s><i>(nada)</i>')+'</pre>';
const usarTxt=x=>x.tipo==='diferente'?'Usar a Forma da Maioria':'Usar a Base';
function item(x,i,rot){const n=x.linhas.length;
  return '<div class="adi'+(x.conferido?' ok':'')+'" data-i="'+i+'"><div class="adc">'+cod('b','Base',x.base)+cod('d',rot,x.destino)+(x.nota?'<p>'+esc(x.nota)+'</p>':'')+
    '<div class="adl">'+x.linhas.slice(0,30).map(l=>'<button data-l="'+l+'" title="Abrir na comparação">linha '+l+'</button>').join('')+(n>30?'<small>e mais '+(n-30)+'</small>':'')+'</div></div>'+
    '<div class="ada"><button class="bt'+(x.conferido?' on':'')+'" data-c aria-pressed="'+x.conferido+'">'+(x.conferido?'✔ Conferido':'Marcar Conferido')+'</button>'+
    '<button class="bt" data-u'+(x.usar?'':' disabled')+' title="'+(x.usar?(x.tipo==='diferente'?'Troca só esse termo pela forma usada nas outras vezes':'Põe de volta o que havia na base, já convertido pelas regras')+(n>1?', nas '+n+' ocorrências':''):'Este trecho precisa ser ajustado na comparação')+'">'+usarTxt(x)+'</button></div></div>'}
/* Desenha os itens de um arquivo em "el". acoes: ver(linha), conferir(itens, valor) => promessa, usar(item). */
function desenhar(el,itens,rot,acoes){
  el.innerHTML=Object.keys(TIPOS).map(t=>{const l=itens.map((x,i)=>[x,i]).filter(([x])=>x.tipo===t);if(!l.length)return'';const n=l.reduce((s,[x])=>s+x.linhas.length,0);
    return '<details class="adg" data-t="'+t+'"'+(t==='comentado'||t==='outro'?'':' open')+'><summary><b>'+TIPOS[t][0]+'</b><span>'+TIPOS[t][1]+'</span><em>'+l.length+(l.length>1?' itens':' item')+(n>l.length?', '+n+' linhas':'')+'</em>'+
      '<button class="bt" data-todos title="Marca todos deste grupo como conferidos">Marcar Todos</button></summary>'+l.map(([x,i])=>item(x,i,rot)).join('')+'</details>'}).join('');
  const marcar=async(l,v)=>{await acoes.conferir(l,v);l.forEach(x=>{x.conferido=v;const d=el.querySelector('[data-i="'+itens.indexOf(x)+'"]'),b=d.querySelector('[data-c]');d.classList.toggle('ok',v);b.classList.toggle('on',v);
    b.setAttribute('aria-pressed',v);b.textContent=v?'✔ Conferido':'Marcar Conferido'})};
  el.onclick=e=>{const b=e.target.closest('button');if(!b)return;const d=b.closest('.adi'),x=d&&itens[+d.dataset.i];
    if('todos'in b.dataset){e.preventDefault();const t=b.closest('.adg').dataset.t,l=itens.filter(y=>y.tipo===t&&!y.conferido);if(l.length)marcar(l,true).catch(acoes.erro)}
    else if('c'in b.dataset)marcar([x],!x.conferido).catch(acoes.erro);
    else if('u'in b.dataset)acoes.usar(x);
    else if(b.dataset.l)acoes.ver(+b.dataset.l)}}
const st=document.createElement('style');st.textContent=css;document.head.appendChild(st);
window.Take3Adap={desenhar,usarTxt,esc,pendentes:l=>l.filter(x=>x.tipo!=='outro'&&!x.conferido).length};
})();
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
