// Take3 - leva um trecho da origem para o destino, convertendo pelas regras do perfil e do projeto (conversao.json).
// Criado por Takeo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    internal static class Conversor
    {
        const string ArqRegras = "conversao.json";

        sealed class RegraConv
        {
            public string Id, Nome, Tipo, Onde, Motivo, Para;
            public Regex De;
            public Dictionary<string, string> Mapa;
        }

        sealed class Marca
        {
            public RegraConv Regra;
            public string De, Para;
        }

        /// <summary>Regras do perfil mais as do projeto. No projeto, o mesmo "id" substitui a regra do perfil ("tipo": "desligada" a remove).</summary>
        static List<RegraConv> Regras(Perfil perfil, string pastaProjeto)
        {
            var r = new List<RegraConv>();
            foreach (string pasta in new[] { perfil.Pasta, pastaProjeto })
            {
                string arq = Path.Combine(pasta, ArqRegras);
                if (!File.Exists(arq)) continue;
                foreach (var d in Util.ListaObj(Util.LerJsonArquivo(arq), "regras"))
                {
                    var n = new RegraConv
                    {
                        Id = Util.Str(d, "id"), Nome = Util.Str(d, "nome"), Tipo = Util.Str(d, "tipo"), Onde = Util.Str(d, "onde"),
                        Motivo = Util.Str(d, "motivo"), Para = Util.Str(d, "para")
                    };
                    r.RemoveAll(x => x.Id == n.Id);
                    if (n.Tipo == "desligada") continue;
                    if (n.Tipo != "auto" && n.Tipo != "destaque" && n.Tipo != "aviso") throw new Exception("Regra \"" + n.Id + "\" com tipo inválido em " + arq);
                    string de = Util.Str(d, "de");
                    var mapa = Util.Obj(d, "mapa");
                    if (mapa.Count > 0)
                    {
                        n.Mapa = mapa.ToDictionary(x => x.Key, x => Convert.ToString(x.Value), StringComparer.OrdinalIgnoreCase);
                        de = @"(?<![\w.])(?:" + string.Join("|", n.Mapa.Keys.Select(Regex.Escape)) + @")\b";
                    }
                    if (de.Length == 0) throw new Exception("Regra \"" + n.Id + "\" sem \"de\" nem \"mapa\" em " + arq);
                    try { n.De = new Regex(de, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2)); }
                    catch (ArgumentException e) { throw new Exception("Regra \"" + n.Id + "\" com expressão inválida em " + arq + ": " + e.Message); }
                    r.Add(n);
                }
            }
            return r;
        }

        public static bool Tem(Perfil perfil, string pastaProjeto)
        {
            return File.Exists(Path.Combine(perfil.Pasta, ArqRegras)) || File.Exists(Path.Combine(pastaProjeto, ArqRegras));
        }

        /// <summary>
        /// Monta a proposta para o trecho origem[i0, i1) x destino[j0, j1): converte a base e a origem pelas mesmas regras e junta em 3 vias com o
        /// destino. Assim so entra o que a origem mudou, e o que o destino ja adaptou fica como esta. Nao grava nada.
        /// </summary>
        public static Dictionary<string, object> Levar(Perfil perfil, string pastaProjeto, string rotO, string rotD, string[] b, string[] o, string[] d,
            int i0, int i1, int j0, int j1)
        {
            if (i0 < 0 || i1 < i0 || i1 > o.Length || j0 < 0 || j1 < j0 || j1 > d.Length) throw new Exception("Trecho inválido.");
            List<RegraConv> regras = Regras(perfil, pastaProjeto);
            int[] bo = Diff.Correspondencia(Aparar(b), Aparar(o));
            int b0 = 0, b1 = b.Length;
            for (int k = i0 - 1; k >= 0; k--) if (bo[k] >= 0) { b0 = bo[k] + 1; break; }
            for (int k = i1; k < o.Length; k++) if (bo[k] >= 0) { b1 = bo[k]; break; }
            if (b1 < b0) b1 = b0;

            List<Marca>[] mb, mo;
            string[] cb = Converter(b, b0, b1, regras, out mb), co = Converter(o, i0, i1, regras, out mo);
            int recuo = Recuo(o, d, i0, i1, j0, j1);
            for (int k = 0; k < co.Length; k++) co[k] = Recuar(co[k], recuo);
            string[] cd = d.Skip(j0).Take(j1 - j0).ToArray();

            var linhas = new List<string>();
            var marcas = new List<object>();
            int conflitos = 0;
            Action<int, int> daOrigem = (ini, n) =>
            {
                for (int k = ini; k < ini + n; k++)
                {
                    foreach (Marca m in mo[k])
                        marcas.Add(new Dictionary<string, object> { { "linha", linhas.Count }, { "tipo", m.Regra.Tipo }, { "nome", m.Regra.Nome },
                            { "motivo", m.Regra.Motivo }, { "de", m.De }, { "para", m.Para } });
                    linhas.Add(co[k]);
                }
            };
            if (d.Length == 0) daOrigem(0, co.Length); // arquivo que so existe na origem
            else
            {
                var mapa = new Dictionary<string, int>(StringComparer.Ordinal);
                int[] kb = Diff.Codificar(Aparar(cb), mapa), kd = Diff.Codificar(Aparar(cd), mapa), ko = Diff.Codificar(Aparar(co), mapa);
                List<Trecho> hd = Diff.Trechos(kb, kd), ho = Diff.Trechos(kb, ko);
                int pos = 0, pd = 0, po = 0, x = 0, y = 0;
                while (x < hd.Count || y < ho.Count)
                {
                    int lo = Math.Min(x < hd.Count ? hd[x].B0 : int.MaxValue, y < ho.Count ? ho[y].B0 : int.MaxValue), hi = lo;
                    int nd = 0, no = 0, qd = 0, qo = 0;
                    for (bool cresceu = true; cresceu; )
                    {
                        cresceu = false;
                        while (x < hd.Count && hd[x].B0 <= hi) { hi = Math.Max(hi, hd[x].B1); nd += Saldo(hd[x++]); qd++; cresceu = true; }
                        while (y < ho.Count && ho[y].B0 <= hi) { hi = Math.Max(hi, ho[y].B1); no += Saldo(ho[y++]); qo++; cresceu = true; }
                    }
                    for (int k = pos; k < lo; k++, po++) linhas.Add(cd[pd++]);
                    nd += hi - lo;
                    no += hi - lo;
                    bool iguais = nd == no && Enumerable.Range(0, nd).All(k => kd[pd + k] == ko[po + k]);
                    if (qo == 0 || iguais) linhas.AddRange(cd.Skip(pd).Take(nd));
                    else if (qd == 0) daOrigem(po, no);
                    else
                    {
                        conflitos++;
                        linhas.Add("<<<<<<< " + rotD);
                        linhas.AddRange(cd.Skip(pd).Take(nd));
                        linhas.Add("=======");
                        daOrigem(po, no);
                        linhas.Add(">>>>>>> " + rotO);
                    }
                    pd += nd;
                    po += no;
                    pos = hi;
                }
                linhas.AddRange(cd.Skip(pd));
            }
            return new Dictionary<string, object>
            {
                { "linhas", linhas }, { "marcas", marcas }, { "conflitos", conflitos }, { "mudou", !linhas.SequenceEqual(cd) },
                { "regras", regras.Count }, { "regrasProjeto", File.Exists(Path.Combine(pastaProjeto, ArqRegras)) }
            };
        }

        static int Saldo(Trecho t) { return (t.L1 - t.L0) - (t.B1 - t.B0); }

        // ---------- conversao ----------
        /// <summary>
        /// Converte as linhas [ini, fim) do arquivo. Le o arquivo desde o comeco para saber se o trecho esta dentro de comentario, "uses" ou
        /// "packed record". Todas as regras olham o texto original; onde duas casam no mesmo ponto, vale a primeira.
        /// </summary>
        static string[] Converter(string[] ls, int ini, int fim, List<RegraConv> regras, out List<Marca>[] marcas)
        {
            var r = new string[fim - ini];
            marcas = new List<Marca>[fim - ini];
            var est = new Estado();
            for (int i = 0; i < fim; i++)
            {
                string s = ls[i] ?? "";
                char[] tipo, ctx;
                est.Ler(s, out tipo, out ctx);
                if (i < ini) continue;
                var achados = new List<KeyValuePair<Match, Marca>>();
                foreach (RegraConv g in regras)
                    foreach (Match m in g.De.Matches(s))
                    {
                        if (m.Length == 0 || !Vale(g.Onde, m, tipo, ctx)) continue;
                        if (achados.Any(a => m.Index < a.Key.Index + a.Key.Length && a.Key.Index < m.Index + m.Length)) continue;
                        string para = g.Tipo == "aviso" ? m.Value : g.Mapa != null ? g.Mapa[m.Value] : m.Result(g.Para);
                        achados.Add(new KeyValuePair<Match, Marca>(m, new Marca { Regra = g, De = m.Value, Para = para }));
                    }
                var sb = new StringBuilder();
                int p = 0;
                marcas[i - ini] = new List<Marca>();
                foreach (var a in achados.OrderBy(x => x.Key.Index))
                {
                    sb.Append(s, p, a.Key.Index - p).Append(a.Value.Para);
                    p = a.Key.Index + a.Key.Length;
                    marcas[i - ini].Add(a.Value);
                }
                r[i - ini] = sb.Append(s, p, s.Length - p).ToString();
            }
            return r;
        }

        static bool Vale(string onde, Match m, char[] tipo, char[] ctx)
        {
            char t = onde == "diretiva" ? 'd' : 'c';
            // Um texto entre aspas no meio do codigo nao impede a regra; comentario e diretiva sim. As pontas precisam ser do tipo pedido.
            int fim = m.Index + m.Length - 1;
            if (tipo[m.Index] != t || tipo[fim] != t) return false;
            for (int k = m.Index; k <= fim; k++) if (tipo[k] != t && !(t == 'c' && tipo[k] == 't')) return false;
            return onde == "uses" ? ctx[m.Index] == 'u' : onde == "registro" ? ctx[m.Index] == 'r' : true;
        }

        /// <summary>Leitor simples de Pascal: separa codigo (c), texto (t), comentario (x) e diretiva (d); contexto uses (u) e packed record (r).</summary>
        sealed class Estado
        {
            string fecha = "";   // fim do comentario de bloco aberto
            bool diretiva, uses, packed;
            int nivel;           // registros abertos dentro de um packed record

            public void Ler(string s, out char[] tipo, out char[] ctx)
            {
                tipo = new char[s.Length];
                ctx = new char[s.Length];
                int i = 0;
                while (i < s.Length)
                {
                    int ini = i;
                    char t = 'c';
                    if (fecha.Length > 0)
                    {
                        int f = s.IndexOf(fecha, i, StringComparison.Ordinal);
                        t = diretiva ? 'd' : 'x';
                        if (f < 0) i = s.Length; else { i = f + fecha.Length; fecha = ""; }
                    }
                    else if (s[i] == '{' || (s[i] == '(' && i + 1 < s.Length && s[i + 1] == '*'))
                    {
                        int n = s[i] == '{' ? 1 : 2;
                        fecha = n == 1 ? "}" : "*)";
                        diretiva = i + n < s.Length && s[i + n] == '$';
                        t = diretiva ? 'd' : 'x';
                        i += n;
                    }
                    else if (s[i] == '/' && i + 1 < s.Length && s[i + 1] == '/') { t = 'x'; i = s.Length; }
                    else if (s[i] == '\'')
                    {
                        t = 't';
                        int f = s.IndexOf('\'', i + 1);
                        i = f < 0 ? s.Length : f + 1;
                    }
                    else if (char.IsLetter(s[i]) || s[i] == '_')
                    {
                        while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_')) i++;
                        Palavra(s.Substring(ini, i - ini).ToLowerInvariant());
                    }
                    else
                    {
                        if (s[i] == ';') uses = false;
                        i++;
                    }
                    for (int k = ini; k < i; k++) { tipo[k] = t; ctx[k] = uses ? 'u' : nivel > 0 ? 'r' : ' '; }
                }
            }

            void Palavra(string p)
            {
                if (p == "uses") uses = true;
                else if (p == "record") { if (nivel > 0 || packed) nivel++; }
                else if (p == "end" && nivel > 0) nivel--;
                packed = p == "packed";
            }
        }

        // ---------- recuo ----------
        /// <summary>Diferenca de recuo entre os lados, medida na linha igual mais proxima do trecho.</summary>
        static int Recuo(string[] o, string[] d, int i0, int i1, int j0, int j1)
        {
            for (int i = i0 - 1, j = j0 - 1; i >= 0 && j >= 0 && o[i].Trim() == d[j].Trim(); i--, j--)
                if (o[i].Trim().Length > 0) return Coluna(d[j]) - Coluna(o[i]);
            for (int i = i1, j = j1; i < o.Length && j < d.Length && o[i].Trim() == d[j].Trim(); i++, j++)
                if (o[i].Trim().Length > 0) return Coluna(d[j]) - Coluna(o[i]);
            return 0;
        }

        static int Coluna(string s)
        {
            int c = 0;
            foreach (char x in s) { if (x == ' ') c++; else if (x == '\t') c = (c / 4 + 1) * 4; else break; }
            return c;
        }

        static string Recuar(string s, int n)
        {
            string t = s.TrimStart(' ', '\t');
            return n == 0 || t.Length == 0 ? s : new string(' ', Math.Max(0, Coluna(s) + n)) + t;
        }

        static string[] Aparar(string[] l) { return l.Select(x => (x ?? "").Trim(' ', '\t')).ToArray(); }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
