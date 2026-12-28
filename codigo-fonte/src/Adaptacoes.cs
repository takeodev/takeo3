// Take3 - Conferir Adaptacoes: o que o destino mudou em relacao a base onde a origem nao mexeu. So le e aponta. Criado por Takeo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    internal static class Adaptacoes
    {
        /// <summary>Troca que leva o destino de volta: linhas [Ini, Fim) viram Novas.</summary>
        internal sealed class Troca
        {
            public int Ini, Fim;
            public List<string> Novas;
        }

        internal sealed class Item
        {
            /// <summary>Alertas: valor, repetida, diferente ou comentado. "outro": o destino difere da base, sem alerta.</summary>
            public string Tipo, Nota = "", Chave;
            public List<string> Base, Destino;
            /// <summary>Um por ocorrencia; Novas nulo quando nao da para trocar sozinho.</summary>
            public List<Troca> Trocas = new List<Troca>();
            public bool Alerta { get { return Tipo != "outro"; } }
        }

        static readonly string[] Ordem = { "valor", "repetida", "diferente", "comentado", "outro" };
        static readonly Regex Pedacos = new Regex(@"'(?:[^']|'')*'|""[^""]*""|\$[0-9A-Fa-f]+|\d+(?:\.\d+)?|[\p{L}_]\w*(?:\.[\p{L}_]\w*)*|\S", RegexOptions.Compiled);
        static readonly Regex Atribuicao = new Regex(@"^[^'""=:<>!(]+(?:\([^()]*\)[^'""=:<>!(]*)?(?::=|=(?!=))", RegexOptions.Compiled);

        // Conversao diferente: o termo precisa ter sido convertido ao menos 4 vezes, e a forma da maioria valer em 3 de cada 4.
        const int MinimoTermo = 4;
        const double Maioria = 0.75;

        /// <summary>
        /// Compara base (ja convertida pelas regras) e destino pelos mesmos blocos da juncao. Olha so onde a origem nao mexeu: o que ela mudou ja
        /// aparece como merge ou conflito.
        /// </summary>
        public static List<Item> Analisar(List<RegraConv> regras, string[] b, string[] o, string[] d)
        {
            string[] cb, kb, kd;
            List<Bloco> blocos = Conversor.Blocos(regras, b, o, d, out cb, out kb, out kd);
            bool[] comB = Conversor.Comentadas(b), comD = Conversor.Comentadas(d), noBloco = new bool[d.Length], vistoB = new bool[b.Length], vistoD = new bool[d.Length];
            int[] par = Parear(blocos, kb, kd, noBloco);
            var inv = Enumerable.Repeat(-1, d.Length).ToArray();
            for (int i = 0; i < par.Length; i++) if (par[i] >= 0) inv[par[i]] = i;
            var r = new List<Item>();

            Repetidas(r, b, cb, kb, d, kd, comD, noBloco, inv, vistoB, vistoD);
            Comentados(r, blocos, b, cb, kb, d, comB, comD, par, vistoB, vistoD);
            for (int i = 0; i < b.Length; i++)
            {
                int j = par[i];
                if (j < 0 || !noBloco[j] || vistoD[j] || comD[j] || !UmValor(kb[i], kd[j])) continue;
                r.Add(new Item { Tipo = "valor", Base = Um(kb[i]), Destino = Um(kd[j]), Trocas = { new Troca { Ini = j, Fim = j + 1, Novas = Um(NoRecuo(cb[i], b[i], d[j])) } } });
                vistoB[i] = vistoD[j] = true;
            }
            Diferentes(r, b, kb, d, kd, comD, noBloco, par, vistoB, vistoD);
            foreach (Bloco k in blocos)
            {
                if (k.Tipo != 'd') continue;
                bool sobra = false;
                for (int i = k.B0; i < k.B1; i++) if (!vistoB[i] && kb[i].Length > 0) sobra = true;
                for (int j = k.D0; j < k.D1; j++) if (!vistoD[j] && kd[j].Length > 0) sobra = true;
                if (!sobra) continue;
                r.Add(new Item { Tipo = "outro", Base = kb.Skip(k.B0).Take(k.B1 - k.B0).ToList(), Destino = kd.Skip(k.D0).Take(k.D1 - k.D0).ToList(),
                    Trocas = { new Troca { Ini = k.D0, Fim = k.D1, Novas = DaBase(b, cb, d, k.B0, k.B1, k.D0) } } });
            }
            return Agrupar(r);
        }

        static List<string> Um(string s) { return new List<string> { s }; }

        static string NoRecuo(string convertida, string daBase, string doDestino) { return Conversor.Recuar(convertida, Conversor.Coluna(doDestino) - Conversor.Coluna(daBase)); }

        static List<string> DaBase(string[] b, string[] cb, string[] d, int b0, int b1, int d0)
        {
            int n = b0 < b1 && d0 < d.Length && d[d0].Trim().Length > 0 && b[b0].Trim().Length > 0 ? Conversor.Coluna(d[d0]) - Conversor.Coluna(b[b0]) : 0;
            return Enumerable.Range(b0, b1 - b0).Select(i => Conversor.Recuar(cb[i], n)).ToList();
        }

        /// <summary>Linha do destino que corresponde a cada linha da base. Nos trechos diferentes, junta as parecidas e, entre elas, as sobras de mesmo tamanho.</summary>
        internal static int[] Parear(List<Bloco> blocos, string[] kb, string[] kd, bool[] noBloco)
        {
            var par = Enumerable.Repeat(-1, kb.Length).ToArray();
            foreach (Bloco k in blocos)
            {
                if (k.Tipo == '=') for (int n = 0; n < k.B1 - k.B0; n++) par[k.B0 + n] = k.D0 + n;
                if (k.Tipo != 'd') continue;
                for (int j = k.D0; j < k.D1; j++) noBloco[j] = true;
                Comparador.Parecidas(kb, k.B0, k.B1, kd, k.D0, k.D1, par);
                int i0 = k.B0, j0 = k.D0;
                for (int i = k.B0; i <= k.B1; i++)
                {
                    if (i < k.B1 && par[i] < 0) continue;
                    int j1 = i < k.B1 ? par[i] : k.D1;
                    if (i - i0 == j1 - j0) for (int n = 0; n < i - i0; n++) par[i0 + n] = j0 + n;
                    if (i < k.B1) { i0 = i + 1; j0 = par[i] + 1; }
                }
            }
            return par;
        }

        // ---------- alertas ----------
        internal static bool Literal(string s) { return s[0] == '\'' || s[0] == '"' || s[0] == '$' && s.Length > 1 || char.IsDigit(s[0]); }

        /// <summary>As linhas sao iguais, menos um texto entre aspas ou um numero.</summary>
        static bool UmValor(string a, string b)
        {
            string[] x = Quebrar(a), y = Quebrar(b);
            if (x.Length != y.Length) return false;
            int n = 0;
            for (int i = 0; i < x.Length; i++)
            {
                bool lit = Literal(x[i]) && Literal(y[i]);
                if (lit ? x[i] == y[i] : x[i].Equals(y[i], StringComparison.OrdinalIgnoreCase)) continue;
                if (!lit || ++n > 1) return false;
            }
            return n == 1;
        }

        internal static string[] Quebrar(string s) { return Pedacos.Matches(s).Cast<Match>().Select(m => m.Value).ToArray(); }

        static void Repetidas(List<Item> r, string[] b, string[] cb, string[] kb, string[] d, string[] kd, bool[] comD, bool[] noBloco, int[] inv, bool[] vistoB, bool[] vistoD)
        {
            var naBase = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i + 1 < kb.Length; i++) if (kb[i].Equals(kb[i + 1], StringComparison.OrdinalIgnoreCase)) naBase.Add(kb[i]);
            for (int j = 0; j + 1 < kd.Length; j++)
            {
                if (!noBloco[j] && !noBloco[j + 1] || vistoD[j] || comD[j] || !kd[j].Equals(kd[j + 1], StringComparison.OrdinalIgnoreCase) || !Atribuicao.IsMatch(kd[j])
                    || naBase.Contains(kd[j])) continue;
                int fim = j + 2;
                while (fim < kd.Length && kd[fim].Equals(kd[j], StringComparison.OrdinalIgnoreCase)) fim++;
                // O que havia na base no lugar: tudo entre a linha correspondente de antes e a de depois.
                int b0 = 0, b1 = kb.Length;
                for (int k = j - 1; k >= 0; k--) if (inv[k] >= 0) { b0 = inv[k] + 1; break; }
                for (int k = fim; k < kd.Length; k++) if (inv[k] >= 0) { b1 = inv[k]; break; }
                bool ok = b0 < b1 && b1 - b0 <= 2 * (fim - j) && kb.Skip(b0).Take(b1 - b0).All(s => Atribuicao.IsMatch(s));
                r.Add(new Item { Tipo = "repetida", Base = ok ? kb.Skip(b0).Take(b1 - b0).ToList() : new List<string>(), Destino = kd.Skip(j).Take(fim - j).ToList(),
                    Trocas = { new Troca { Ini = j, Fim = fim, Novas = ok ? DaBase(b, cb, d, b0, b1, j) : null } } });
                if (ok) for (int i = b0; i < b1; i++) vistoB[i] = true;
                for (int k = j; k < fim; k++) vistoD[k] = true;
            }
        }

        /// <summary>A linha tem algum nome proprio, e nao so begin, end, else...</summary>
        static bool TemNome(string s)
        {
            return Quebrar(s).Any(x => (char.IsLetter(x[0]) || x[0] == '_') && !Conversor.Comuns.Contains(x));
        }

        static string SemComentario(string s)
        {
            s = s.Trim();
            if (s.StartsWith("//")) s = s.TrimStart('/');
            else if (s.StartsWith("{")) s = s.Substring(1).TrimEnd('}');
            else if (s.StartsWith("(*")) { s = s.Substring(2); if (s.EndsWith("*)")) s = s.Substring(0, s.Length - 2); }
            return s.Trim();
        }

        static void Comentados(List<Item> r, List<Bloco> blocos, string[] b, string[] cb, string[] kb, string[] d, bool[] comB, bool[] comD, int[] par, bool[] vistoB, bool[] vistoD)
        {
            Action<int, int, bool> achou = (i, j, troca) =>
            {
                r.Add(new Item { Tipo = "comentado", Base = Um(kb[i]), Destino = Um(d[j].Trim()), Trocas = { new Troca { Ini = j, Fim = j + 1, Novas = troca ? Um(NoRecuo(cb[i], b[i], d[j])) : null } } });
                vistoB[i] = vistoD[j] = true;
            };
            foreach (Bloco k in blocos)
            {
                if (k.Tipo == '=') // mesma linha, dentro de um comentario de varias linhas que o destino abriu
                {
                    for (int n = 0; n < k.B1 - k.B0; n++)
                        if (comD[k.D0 + n] && !comB[k.B0 + n] && TemNome(kb[k.B0 + n])) achou(k.B0 + n, k.D0 + n, false);
                    continue;
                }
                if (k.Tipo != 'd') continue;
                int de = k.B0, antes = r.Count;
                var simples = new List<int[]>(); // begin, end...: nao viram item, mas tambem nao sobram como trecho diferente
                for (int j = k.D0; j < k.D1; j++)
                {
                    if (!comD[j] || vistoD[j]) continue;
                    string s = SemComentario(d[j]);
                    for (int i = de; i < k.B1; i++)
                    {
                        if (vistoB[i] || comB[i] || !Igual(s, kb[i]) && !Igual(s, b[i])) continue;
                        if (TemNome(s)) achou(i, j, true); else simples.Add(new[] { i, j });
                        de = i + 1; // o codigo comentado segue a ordem da base
                        break;
                    }
                }
                if (r.Count > antes) foreach (int[] x in simples) { vistoB[x[0]] = true; vistoD[x[1]] = true; }
            }
        }

        static bool Igual(string a, string b)
        {
            Func<string, string> so = s => new string(s.Where(c => c != ' ' && c != '\t').ToArray());
            return so(a).Equals(so(b), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Nomes trocados de uma linha para a outra, quando o resto dela e igual. O comeco em comum do nome nao conta ("x.Cor" => "x.Fundo": Cor => Fundo).</summary>
        static IEnumerable<KeyValuePair<string, string>> Termos(string a, string b)
        {
            string[] x = Quebrar(a), y = Quebrar(b);
            var r = new List<KeyValuePair<string, string>>();
            if (x.Length != y.Length) return r;
            for (int i = 0; i < x.Length; i++)
            {
                if (x[i].Equals(y[i], StringComparison.OrdinalIgnoreCase)) continue;
                if (Literal(x[i]) && Literal(y[i])) continue;
                if (!Nome(x[i]) || !Nome(y[i])) return new KeyValuePair<string, string>[0];
                string[] p = x[i].Split('.'), q = y[i].Split('.');
                int n = 0;
                while (n < p.Length - 1 && n < q.Length - 1 && p[n].Equals(q[n], StringComparison.OrdinalIgnoreCase)) n++;
                r.Add(new KeyValuePair<string, string>(string.Join(".", p.Skip(n)), string.Join(".", q.Skip(n))));
            }
            return r;
        }

        internal static bool Nome(string s) { return char.IsLetter(s[0]) || s[0] == '_'; }

        static void Diferentes(List<Item> r, string[] b, string[] kb, string[] d, string[] kd, bool[] comD, bool[] noBloco, int[] par, bool[] vistoB, bool[] vistoD)
        {
            // Conta pela base original, para valer tambem o que as regras do projeto ja convertem.
            var formas = new Dictionary<string, Dictionary<string, List<int>>>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < b.Length; i++)
            {
                if (par[i] < 0 || comD[par[i]]) continue;
                foreach (var t in Termos(b[i].Trim(), d[par[i]].Trim()))
                {
                    Dictionary<string, List<int>> f;
                    if (!formas.TryGetValue(t.Key, out f)) formas[t.Key] = f = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
                    if (!f.ContainsKey(t.Value)) f[t.Value] = new List<int>();
                    f[t.Value].Add(i);
                }
            }
            foreach (var t in formas)
            {
                int total = t.Value.Sum(x => x.Value.Count);
                var maior = t.Value.OrderByDescending(x => x.Value.Count).First();
                if (total < MinimoTermo || t.Value.Count < 2 || maior.Value.Count < Maioria * total) continue;
                foreach (var f in t.Value.Where(x => x.Key != maior.Key))
                    foreach (int i in f.Value)
                    {
                        int j = par[i];
                        if (!noBloco[j] || vistoD[j]) continue;
                        string nova = new Regex(@"(?<!\w)" + Regex.Escape(f.Key) + @"(?!\w)", RegexOptions.IgnoreCase).Replace(d[j], m => maior.Key, 1);
                        r.Add(new Item { Tipo = "diferente", Base = Um(kb[i]), Destino = Um(kd[j]),
                            Nota = "\"" + t.Key + "\" virou \"" + maior.Key + "\" em " + maior.Value.Count + " vezes e \"" + f.Key + "\" aqui.",
                            Trocas = { new Troca { Ini = j, Fim = j + 1, Novas = Um(nova) } } });
                        vistoB[i] = vistoD[j] = true;
                    }
            }
        }

        /// <summary>
        /// Junta as repeticoes. A chave sai do conteudo e da quantidade: inserir linhas em outro ponto nao desfaz a marca de conferido, mas mudar a
        /// linha do destino, ou aparecer mais uma ocorrencia, sim.
        /// </summary>
        static List<Item> Agrupar(List<Item> l)
        {
            var r = new List<Item>();
            foreach (var g in l.GroupBy(x => x.Tipo + "\n" + string.Join("\n", x.Base).ToLowerInvariant() + "\n=>\n" + (x.Tipo == "comentado" ? "" : string.Join("\n", x.Destino))))
            {
                Item a = g.First();
                a.Trocas = g.SelectMany(x => x.Trocas).OrderBy(x => x.Ini).ToList();
                a.Chave = Util.HashCurto(g.Key + "\n" + a.Trocas.Count);
                r.Add(a);
            }
            return r.OrderBy(x => Array.IndexOf(Ordem, x.Tipo)).ThenBy(x => x.Trocas[0].Ini).ToList();
        }

        // ---------- projeto ----------
        static string Arq(string pastaProjeto) { return Path.Combine(pastaProjeto, "conferidos.json"); }

        static Dictionary<string, object> Conferidos(string pastaProjeto)
        {
            return new Dictionary<string, object>(Util.Obj(Util.LerJsonArquivo(Arq(pastaProjeto)), "conferidos"), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Marca (ou desmarca) itens do arquivo como conferidos.</summary>
        public static void Marcar(string pastaProjeto, string rel, IEnumerable<string> chaves, bool conferido)
        {
            var c = Conferidos(pastaProjeto);
            var l = new HashSet<string>(Util.Lista(c, rel));
            foreach (string k in chaves) if (conferido) l.Add(k); else l.Remove(k);
            if (l.Count > 0) c[rel] = l.ToList(); else c.Remove(rel);
            Util.GravarJson(Arq(pastaProjeto), new Dictionary<string, object> { { "conferidos", c } });
        }

        /// <summary>So codigo: em arquivo de projeto e de configuracao, valor diferente e o normal.</summary>
        internal static bool Serve(Perfil perfil, string rel)
        {
            string ext = Path.GetExtension(rel).ToLowerInvariant();
            return perfil.Tipo(ext) == "texto" && (perfil.ExtCodigo.Count == 0 || perfil.ExtCodigo.Contains(ext));
        }

        /// <summary>Itens de um arquivo. Com "destino", usa esse texto (o que esta na tela do comparador) no lugar do gravado.</summary>
        static List<Item> DoArquivo(Dictionary<string, object> cfg, Perfil perfil, List<RegraConv> regras, string rel, string[] destino, out string[] linhas, out string hash)
        {
            linhas = new string[0];
            hash = "";
            if (!Serve(perfil, rel)) return new List<Item>();
            var a = Comparador.Abrir(cfg, rel, false);
            Func<string, Dictionary<string, object>> lado = k => (Dictionary<string, object>)a[k];
            if (!Util.Bool(lado("base"), "existe") || !Util.Bool(lado("destino"), "existe")) return new List<Item>();
            string[] b = (string[])lado("base")["linhas"], o = Util.Bool(lado("origem"), "existe") ? (string[])lado("origem")["linhas"] : b;
            linhas = destino ?? (string[])lado("destino")["linhas"];
            hash = Util.Str(lado("destino"), "hash");
            return Analisar(Conversor.RegrasDe(regras, perfil, rel), b, o, linhas);
        }

        static Dictionary<string, object> ParaJson(Item x, HashSet<string> conferidos)
        {
            bool usar = x.Trocas.All(t => t.Novas != null);
            return new Dictionary<string, object> { { "chave", x.Chave }, { "tipo", x.Tipo }, { "nota", x.Nota }, { "base", x.Base }, { "destino", x.Destino },
                { "linhas", x.Trocas.Select(t => t.Ini + 1).ToList() }, { "conferido", conferidos.Contains(x.Chave) }, { "usar", usar },
                { "trocas", x.Trocas.Select(t => new Dictionary<string, object> { { "ini", t.Ini }, { "fim", t.Fim }, { "novas", t.Novas } }).ToList() } };
        }

        /// <summary>Alertas de cada arquivo e quantos trechos sem alerta ha; com "completo", tambem esses trechos. Arquivo sem nada nao aparece.</summary>
        public static List<Dictionary<string, object>> Listar(Dictionary<string, object> cfg, string pastaProjeto, IEnumerable<string> arquivos, bool completo, string[] destino = null)
        {
            Perfil perfil = Perfil.Por(Perfil.Carregar(), Util.Str(cfg, "perfil"));
            var regras = Conversor.PorThread(Conversor.Regras(perfil, pastaProjeto));
            var marcas = Conferidos(pastaProjeto);
            Comparador.Raizes(cfg, out perfil); // guarda as pastas em cfg antes de dividir os arquivos entre os nucleos
            return arquivos.AsParallel().AsOrdered().WithDegreeOfParallelism(Math.Max(1, Math.Min(8, Environment.ProcessorCount - 1))).Select(rel =>
            {
                List<Item> l;
                string[] linhas;
                string hash;
                try { l = DoArquivo(cfg, perfil, regras.Value, rel, destino, out linhas, out hash); }
                catch (Exception e) { return new Dictionary<string, object> { { "arquivo", rel }, { "erro", e.Message } }; }
                if (l.Count == 0) return null;
                var c = new HashSet<string>(Util.Lista(marcas, rel));
                return new Dictionary<string, object> { { "arquivo", rel }, { "itens", l.Where(x => completo || x.Alerta).Select(x => ParaJson(x, c)).ToList() },
                    { "pendentes", l.Count(x => x.Alerta && !c.Contains(x.Chave)) }, { "alertas", l.Count(x => x.Alerta) }, { "outros", l.Count(x => !x.Alerta) } };
            }).Where(x => x != null).ToList();
        }

        /// <summary>Grava no destino, com backup, a versao da base convertida (na conversao diferente, a forma da maioria), em todas as ocorrencias do item.</summary>
        public static Dictionary<string, object> UsarBase(Dictionary<string, object> cfg, string pastaProjeto, string rel, string chave)
        {
            Perfil perfil = Perfil.Por(Perfil.Carregar(), Util.Str(cfg, "perfil"));
            string[] linhas;
            string hash;
            Item x = DoArquivo(cfg, perfil, Conversor.Regras(perfil, pastaProjeto), rel, null, out linhas, out hash).FirstOrDefault(i => i.Chave == chave);
            if (x == null) throw new Exception("O destino mudou depois da lista. Abra a conferência de novo.");
            if (x.Trocas.Any(t => t.Novas == null)) throw new Exception("Este trecho precisa ser ajustado na comparação.");
            var l = linhas.ToList();
            foreach (Troca t in x.Trocas.OrderByDescending(t => t.Ini)) { l.RemoveRange(t.Ini, t.Fim - t.Ini); l.InsertRange(t.Ini, t.Novas); }
            return Comparador.Gravar(cfg, pastaProjeto, rel, "destino", l, hash);
        }

        /// <summary>Arquivos do inventario que podem ter adaptacao: de texto, na base e no destino, e nao ignorados.</summary>
        public static IEnumerable<string> Alvos(List<Dictionary<string, string>> inventario)
        {
            Func<Dictionary<string, string>, string, bool> sim = (x, k) => x.ContainsKey(k) && x[k].Equals("True", StringComparison.OrdinalIgnoreCase);
            return inventario.Where(x => sim(x, "Base") && sim(x, "D13") && x["Tipo"] == "texto" && !x["Classe"].StartsWith("X")).Select(x => x["Arquivo"]);
        }

        /// <summary>Alertas ainda nao conferidos dos arquivos do inventario, para o merge sem painel e a conclusao.</summary>
        public static List<object> Resumo(Dictionary<string, object> cfg, string pastaProjeto, List<Dictionary<string, string>> inventario)
        {
            var r = new List<object>();
            foreach (var f in Listar(cfg, pastaProjeto, Alvos(inventario), false))
            {
                if (!f.ContainsKey("itens")) continue;
                foreach (var i in (List<Dictionary<string, object>>)f["itens"])
                    if (!Util.Bool(i, "conferido"))
                        r.Add(new Dictionary<string, object> { { "arquivo", f["arquivo"] }, { "tipo", i["tipo"] }, { "linhas", i["linhas"] }, { "base", i["base"] },
                            { "destino", i["destino"] }, { "nota", i["nota"] } });
            }
            return r;
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
