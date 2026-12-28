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
    internal sealed class RegraConv
    {
        public string Id, Nome, Tipo, Onde, Motivo, Para;
        public Regex De;
        public Dictionary<string, string> Mapa;
    }

    /// <summary>Conflito da juncao: Linhas[Ini, Fim) do resultado (com os marcadores) e as versoes de cada lado.</summary>
    internal sealed class Decisao
    {
        public int Ini, Fim;
        /// <summary>Linha do destino (a partir de 1) em que o conflito comeca.</summary>
        public int Linha;
        /// <summary>O trecho da origem ja existe no destino, em outro ponto por perto.</summary>
        public bool Repetido;
        /// <summary>Sugestao: juncao pronta quando um lado so removeu e o outro so acrescentou (null se nao for o caso).</summary>
        public List<string> Destino, Base, Origem, Sugestao;
    }

    internal sealed class JuncaoConvertida
    {
        public List<string> Linhas = new List<string>();
        public List<object> Marcas = new List<object>();
        public List<Decisao> Decisoes = new List<Decisao>();
        /// <summary>Trechos da origem aplicados sem conflito, contando os que so mudaram o recuo.</summary>
        public int Aplicados;
        public int LinhasConflito;
        /// <summary>O resultado difere do destino.</summary>
        public bool Mudou;
    }

    internal static class Conversor
    {
        const string ArqRegras = "conversao.json";

        sealed class Marca
        {
            public RegraConv Regra;
            public string De, Para;
        }

        /// <summary>Regras do perfil mais as do projeto. No projeto, o mesmo "id" substitui a regra do perfil ("tipo": "desligada" a remove).</summary>
        public static List<RegraConv> Regras(Perfil perfil, string pastaProjeto)
        {
            var r = new List<RegraConv>();
            foreach (string pasta in new[] { perfil.Pasta, pastaProjeto })
            {
                string arq = Path.Combine(pasta, ArqRegras);
                if (!File.Exists(arq)) continue;
                foreach (var d in Util.ListaObj(Util.LerJsonArquivo(arq), "regras")) Incluir(r, d, arq);
            }
            return r;
        }

        // Expressoes ja compiladas: compilar custa caro, e as mesmas regras valem para todos os arquivos.
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Regex> Prontas = new System.Collections.Concurrent.ConcurrentDictionary<string, Regex>();

        static void Incluir(List<RegraConv> r, Dictionary<string, object> d, string arq)
        {
            var n = new RegraConv
            {
                Id = Util.Str(d, "id"), Nome = Util.Str(d, "nome"), Tipo = Util.Str(d, "tipo"), Onde = Util.Str(d, "onde"),
                Motivo = Util.Str(d, "motivo"), Para = Util.Str(d, "para")
            };
            r.RemoveAll(x => x.Id == n.Id);
            if (n.Tipo == "desligada") return;
            if (n.Tipo != "auto" && n.Tipo != "destaque" && n.Tipo != "aviso") throw new Exception("Regra \"" + n.Id + "\" com tipo inválido em " + arq);
            string de = Util.Str(d, "de");
            var mapa = Util.Obj(d, "mapa");
            if (mapa.Count > 0)
            {
                n.Mapa = mapa.ToDictionary(x => x.Key, x => Convert.ToString(x.Value), StringComparer.OrdinalIgnoreCase);
                de = @"(?<![\w.])(?:" + string.Join("|", n.Mapa.Keys.Select(Regex.Escape)) + @")\b";
            }
            if (de.Length == 0) throw new Exception("Regra \"" + n.Id + "\" sem \"de\" nem \"mapa\" em " + arq);
            try { n.De = Prontas.GetOrAdd(de, x => new Regex(x, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled, TimeSpan.FromSeconds(2))); }
            catch (ArgumentException e) { throw new Exception("Regra \"" + n.Id + "\" com expressão inválida em " + arq + ": " + e.Message); }
            r.Add(n);
        }

        /// <summary>
        /// Regra criada na tela. "literal": o texto de "de" vale como esta (palavra inteira), nao como expressao regular.
        /// </summary>
        static Dictionary<string, object> Pronta(Dictionary<string, object> q)
        {
            string de = Util.Str(q, "de").Trim(), para = Util.Str(q, "para").Trim(), nome = Util.Str(q, "nome").Trim();
            if (de.Length == 0) throw new Exception("Informe o texto a procurar.");
            if (Util.Bool(q, "literal"))
            {
                Func<char, bool> letra = c => char.IsLetterOrDigit(c) || c == '_';
                para = para.Replace("$", "$$");
                de = (letra(de[0]) ? @"(?<![\w.])" : "") + Regex.Escape(de).Replace("\\ ", "\\s+") + (letra(de[de.Length - 1]) ? @"\b" : "");
            }
            if (nome.Length == 0) nome = Util.Str(q, "de").Trim();
            string id = Regex.Replace(nome.ToLowerInvariant().Normalize(NormalizationForm.FormD), @"\p{M}", "");
            id = Regex.Replace(id, "[^a-z0-9]+", "-").Trim('-');
            return new Dictionary<string, object> { { "id", id.Length > 0 ? id : "regra" }, { "nome", nome }, { "tipo", Util.Str(q, "tipo") }, { "onde", Util.Str(q, "onde") },
                { "motivo", Util.Str(q, "motivo").Trim() }, { "de", de }, { "para", para } };
        }

        /// <summary>Aplica so a regra nova na linha de exemplo.</summary>
        public static Dictionary<string, object> Testar(Dictionary<string, object> q)
        {
            var l = new List<RegraConv>();
            Incluir(l, Pronta(q), "regra nova");
            // No contexto "uses" ou "registro", a linha de exemplo sozinha nao basta: entra a linha que abre o contexto.
            string onde = Util.Str(q, "onde"), abre = onde == "uses" ? "uses" : onde == "registro" ? "x = packed record" : "";
            List<Marca>[] m;
            string r = Converter(new[] { abre, Util.Str(q, "linha") }, 1, 2, l, out m)[0];
            return new Dictionary<string, object> { { "resultado", r }, { "aplicou", m[0].Count > 0 } };
        }

        /// <summary>Acrescenta a regra ao conversao.json do projeto, com backup do arquivo atual.</summary>
        public static void Criar(Perfil perfil, string pastaProjeto, Dictionary<string, object> q)
        {
            var nova = Pronta(q);
            Incluir(new List<RegraConv>(), nova, "regra nova");
            string arq = Path.Combine(pastaProjeto, ArqRegras);
            var j = File.Exists(arq) ? Util.LerJson(File.ReadAllText(arq, Encoding.UTF8)) : new Dictionary<string, object>();
            var lista = Util.ListaObj(j, "regras");
            string id = Util.Str(nova, "id");
            var usados = new HashSet<string>(lista.Select(x => Util.Str(x, "id")).Concat(Regras(perfil, pastaProjeto).Select(x => x.Id)), StringComparer.OrdinalIgnoreCase);
            for (int n = 2; usados.Contains(Util.Str(nova, "id")); n++) nova["id"] = id + "-" + n;
            lista.Add(nova);
            if (File.Exists(arq)) Comparador.Guardar(pastaProjeto, "projeto", pastaProjeto, arq);
            // Uma regra por linha, para continuar facil de editar a mao.
            var sb = new StringBuilder("{\r\n");
            foreach (var k in j.Where(x => x.Key != "regras")) sb.Append("  ").Append(Legivel(k.Key)).Append(": ").Append(Legivel(k.Value)).Append(",\r\n");
            sb.Append("  \"regras\": [\r\n    ").Append(string.Join(",\r\n    ", lista.Select(Legivel))).Append("\r\n  ]\r\n}\r\n");
            Util.GravarTexto(arq, sb.ToString(), Util.Utf8);
        }

        /// <summary>JSON sem os escapes desnecessarios que o serializador poe em aspas simples, sinais de menor e maior e "e" comercial.</summary>
        static string Legivel(object o)
        {
            return Regex.Replace(Util.Json(o), @"(?<!\\)((?:\\\\)*)\\u00(27|3c|3e|26)", m => m.Groups[1].Value + (char)Convert.ToInt32(m.Groups[2].Value, 16));
        }

        public static bool Tem(Perfil perfil, string pastaProjeto)
        {
            return File.Exists(Path.Combine(perfil.Pasta, ArqRegras)) || File.Exists(Path.Combine(pastaProjeto, ArqRegras));
        }

        /// <summary>Regras que valem para o arquivo: nenhuma quando o perfil lista as extensoes de codigo e a do arquivo nao esta nela.</summary>
        public static List<RegraConv> RegrasDe(List<RegraConv> regras, Perfil perfil, string arquivo)
        {
            bool vale = perfil.ExtCodigo == null || perfil.ExtCodigo.Count == 0 || perfil.ExtCodigo.Contains(Path.GetExtension(arquivo ?? "").ToLowerInvariant());
            return vale ? regras : new List<RegraConv>();
        }

        /// <summary>
        /// Monta a proposta para o trecho origem[i0, i1) x destino[j0, j1), sem gravar nada. O arquivo inteiro (0 ao fim nos dois lados) da o mesmo
        /// resultado do inventario.
        /// </summary>
        public static Dictionary<string, object> Levar(Perfil perfil, string pastaProjeto, string arquivo, string rotO, string rotD, string[] b, string[] o,
            string[] d, int i0, int i1, int j0, int j1)
        {
            if (i0 < 0 || i1 < i0 || i1 > o.Length || j0 < 0 || j1 < j0 || j1 > d.Length) throw new Exception("Trecho inválido.");
            List<RegraConv> regras = RegrasDe(Regras(perfil, pastaProjeto), perfil, arquivo);
            JuncaoConvertida j;
            if (i0 == 0 && j0 == 0 && i1 == o.Length && j1 == d.Length) j = Juntar(regras, b, o, d, rotO, "BASE", rotD);
            else
            {
                int[] bo = Diff.Correspondencia(Aparar(b), Aparar(o));
                int b0 = 0, b1 = b.Length;
                for (int k = i0 - 1; k >= 0; k--) if (bo[k] >= 0) { b0 = bo[k] + 1; break; }
                for (int k = i1; k < o.Length; k++) if (bo[k] >= 0) { b1 = bo[k]; break; }
                j = Juntar(regras, b, b0, Math.Max(b0, b1), o, i0, i1, d, j0, j1, rotO, null, rotD);
            }
            return new Dictionary<string, object>
            {
                { "linhas", j.Linhas }, { "marcas", j.Marcas }, { "conflitos", j.Decisoes.Count }, { "mudou", j.Mudou }, { "aplicados", j.Aplicados },
                { "decisoes", j.Decisoes.Select(x => new Dictionary<string, object> { { "ini", x.Ini }, { "fim", x.Fim }, { "destino", x.Destino },
                    { "base", x.Base }, { "origem", x.Origem }, { "sugestao", x.Sugestao }, { "repetido", x.Repetido } }).ToList() },
                { "regras", regras.Count }, { "regrasProjeto", File.Exists(Path.Combine(pastaProjeto, ArqRegras)) }
            };
        }

        /// <summary>Junta o arquivo inteiro. Linhas vazias no fim do arquivo nao contam como mudanca; ficam as do destino.</summary>
        public static JuncaoConvertida Juntar(List<RegraConv> regras, string[] b, string[] o, string[] d, string rotO, string rotB, string rotD)
        {
            int fd = SemVaziasNoFim(d);
            JuncaoConvertida r = Juntar(regras, b, 0, SemVaziasNoFim(b), o, 0, SemVaziasNoFim(o), d, 0, fd, rotO, rotB, rotD);
            for (int k = fd; k < d.Length; k++) r.Linhas.Add(d[k]);
            return r;
        }

        static int SemVaziasNoFim(string[] l)
        {
            int n = l.Length;
            while (n > 0 && (l[n - 1] ?? "").Trim(' ', '\t').Length == 0) n--;
            return n;
        }

        /// <summary>
        /// Juncao em 3 vias usada pelo inventario, pelo comparador e pelo merge assistido. Compara sem os espacos das pontas e com a base e a origem
        /// convertidas pelas mesmas regras: so entra o que a origem mudou, e o que o destino ja adaptou fica como esta. Quando so a origem mudou o
        /// recuo de uma linha, vale o recuo dela. rotB nulo: conflito sem a parte da base.
        /// </summary>
        static JuncaoConvertida Juntar(List<RegraConv> regras, string[] b, int b0, int b1, string[] o, int i0, int i1, string[] d, int j0, int j1,
            string rotO, string rotB, string rotD)
        {
            var r = new JuncaoConvertida();
            List<Marca>[] mb, mo, md;
            string[] cb = Converter(b, b0, b1, regras, out mb), co = Converter(o, i0, i1, regras, out mo);
            string[] kcb = Aparar(cb), kco = Aparar(co), kcd = Aparar(d.Skip(j0).Take(j1 - j0).ToArray());
            if (regras.Count > 0)
            {
                // O destino pode ainda ter linhas sem converter. Compara a versao convertida delas so quando e ela que existe na base ou na origem.
                var ja = new HashSet<string>(kcb.Concat(kco), StringComparer.Ordinal);
                string[] conv = Aparar(Converter(d, j0, j1, regras, out md));
                for (int k = 0; k < kcd.Length; k++) if (!ja.Contains(kcd[k]) && ja.Contains(conv[k])) kcd[k] = conv[k];
            }
            var mapa = new Dictionary<string, int>(StringComparer.Ordinal);
            List<Bloco> blocos = d.Length == 0 // arquivo que so existe na origem
                ? new List<Bloco> { new Bloco { Tipo = 'o', B1 = cb.Length, O1 = co.Length } }
                : Diff.Blocos(Diff.Codificar(kcb, mapa), Diff.Codificar(kcd, mapa), Diff.Codificar(kco, mapa));
            int padrao = Recuo(o, d, i0, i1, j0, j1);

            for (int x = 0; x < blocos.Count; x++)
            {
                Bloco k = blocos[x];
                if (k.Tipo == '=')
                {
                    bool recuou = false;
                    for (int n = 0; n < k.B1 - k.B0; n++)
                    {
                        string lb = b[b0 + k.B0 + n], lo = o[i0 + k.O0 + n], ld = d[j0 + k.D0 + n];
                        bool deLa = kcb[k.B0 + n].Length > 0 && Coluna(lb) != Coluna(lo) && Coluna(lb) == Coluna(ld);
                        if (deLa && !recuou) r.Aplicados++;
                        recuou = deLa || recuou && kcb[k.B0 + n].Length == 0;
                        if (deLa) r.Mudou = true;
                        r.Linhas.Add(deLa ? lo.Substring(0, lo.Length - lo.TrimStart(' ', '\t').Length) + ld.TrimStart(' ', '\t') : ld);
                    }
                    continue;
                }
                if (k.Tipo == 'd' || k.Tipo == 'i') { for (int n = k.D0; n < k.D1; n++) r.Linhas.Add(d[j0 + n]); continue; }

                int recuo = RecuoPerto(blocos, x, b, b0, d, j0, kcb, padrao);
                Func<List<string>> daOrigem = () =>
                {
                    var l = new List<string>();
                    for (int n = k.O0; n < k.O1; n++) l.Add(Recuar(co[n], recuo));
                    return l;
                };
                Action marcar = () =>
                {
                    for (int n = k.O0; n < k.O1; n++)
                        foreach (Marca m in mo[n])
                            r.Marcas.Add(new Dictionary<string, object> { { "linha", r.Linhas.Count + n - k.O0 }, { "tipo", m.Regra.Tipo }, { "nome", m.Regra.Nome },
                                { "motivo", m.Regra.Motivo }, { "de", m.De }, { "para", m.Para } });
                };
                r.Mudou = true;
                if (k.Tipo == 'o')
                {
                    r.Aplicados++;
                    marcar();
                    r.Linhas.AddRange(daOrigem());
                    continue;
                }
                var c = new Decisao { Ini = r.Linhas.Count, Linha = j0 + k.D0 + 1, Repetido = k.Repetido, Origem = daOrigem(), Destino = new List<string>(), Base = new List<string>() };
                for (int n = k.D0; n < k.D1; n++) c.Destino.Add(d[j0 + n]);
                for (int n = k.B0; n < k.B1; n++) c.Base.Add(b[b0 + n]);
                c.Sugestao = Sugerir(k, kcb, kcd, kco, c);
                r.Linhas.Add("<<<<<<< " + rotD);
                r.Linhas.AddRange(c.Destino);
                if (rotB != null) { r.Linhas.Add("||||||| " + rotB); r.Linhas.AddRange(c.Base); }
                r.Linhas.Add("=======");
                marcar();
                r.Linhas.AddRange(c.Origem);
                r.Linhas.Add(">>>>>>> " + rotO);
                c.Fim = r.Linhas.Count;
                r.LinhasConflito += c.Destino.Count + c.Base.Count + c.Origem.Count + 2;
                r.Decisoes.Add(c);
            }
            return r;
        }

        /// <summary>Quanto o destino deslocou o recuo da base perto do bloco x: na linha igual mais proxima, antes ou depois dele.</summary>
        static int RecuoPerto(List<Bloco> l, int x, string[] b, int b0, string[] d, int j0, string[] kb, int padrao)
        {
            for (int y = x - 1; y >= 0; y--)
                if (l[y].Tipo == '=')
                    for (int n = l[y].B1 - l[y].B0 - 1; n >= 0; n--)
                        if (kb[l[y].B0 + n].Length > 0) return Coluna(d[j0 + l[y].D0 + n]) - Coluna(b[b0 + l[y].B0 + n]);
            for (int y = x + 1; y < l.Count; y++)
                if (l[y].Tipo == '=')
                    for (int n = 0; n < l[y].B1 - l[y].B0; n++)
                        if (kb[l[y].B0 + n].Length > 0) return Coluna(d[j0 + l[y].D0 + n]) - Coluna(b[b0 + l[y].B0 + n]);
            return padrao;
        }

        /// <summary>
        /// Um lado so removeu linhas da base e o outro so acrescentou: a juncao e o lado que acrescentou, sem as linhas removidas. Linhas em branco
        /// nao contam como remocao nem acrescimo.
        /// </summary>
        static List<string> Sugerir(Bloco k, string[] kb, string[] kd, string[] ko, Decisao c)
        {
            if (k.Repetido) return null;
            string[] b = Cheias(kb, k.B0, k.B1), d = Cheias(kd, k.D0, k.D1), o = Cheias(ko, k.O0, k.O1);
            bool deD = Contem(d, b) && Contem(b, o), deO = Contem(o, b) && Contem(b, d);
            if (!deD && !deO) return null;
            string[] mais = deD ? kd.Skip(k.D0).Take(k.D1 - k.D0).ToArray() : ko.Skip(k.O0).Take(k.O1 - k.O0).ToArray();
            int[] naBase = Diff.Correspondencia(b, mais);
            var fica = new HashSet<int>(Diff.Correspondencia(b, deD ? o : d));
            // A base precisa caber inteira no lado que acrescentou, na mesma ordem, para saber o que cada linha e.
            if (naBase.Count(x => x >= 0) != b.Length || fica.Contains(-1)) return null;
            return (deD ? c.Destino : c.Origem).Where((s, n) => naBase[n] < 0 || fica.Contains(naBase[n])).ToList();
        }

        static string[] Cheias(string[] l, int ini, int fim) { return l.Skip(ini).Take(fim - ini).Where(x => x.Length > 0).ToArray(); }

        /// <summary>Todas as linhas de b aparecem em a, na mesma ordem.</summary>
        static bool Contem(string[] a, string[] b)
        {
            int n = 0;
            foreach (string s in a) if (n < b.Length && s == b[n]) n++;
            return n == b.Length;
        }

        /// <summary>Regra que se aplica a uma linha, para a conferencia final.</summary>
        internal sealed class Achado
        {
            public string Nome, Motivo;
        }

        /// <summary>Texto de cada linha como a juncao compara (convertido e sem os espacos das pontas) e as regras que se aplicam a ela.</summary>
        internal static string[] Chaves(string[] linhas, List<RegraConv> regras, out List<Achado>[] achados)
        {
            List<Marca>[] m;
            string[] r = Aparar(Converter(linhas, 0, linhas.Length, regras, out m));
            achados = m.Select(x => x.Select(y => new Achado { Nome = y.Regra.Nome, Motivo = y.Regra.Motivo ?? "" }).ToList()).ToArray();
            return r;
        }

        // ---------- conversao ----------
        /// <summary>Linhas em que nenhuma regra casa: as tres versoes repetem quase tudo, e testar cada regra em cada linha e o que mais demora.</summary>
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<List<RegraConv>, HashSet<string>> Livres =
            new System.Runtime.CompilerServices.ConditionalWeakTable<List<RegraConv>, HashSet<string>>();

        /// <summary>
        /// Converte as linhas [ini, fim) do arquivo. Le o arquivo desde o comeco para saber se o trecho esta dentro de comentario, "uses" ou
        /// "packed record". Todas as regras olham o texto original; onde duas casam no mesmo ponto, vale a primeira.
        /// </summary>
        static string[] Converter(string[] ls, int ini, int fim, List<RegraConv> regras, out List<Marca>[] marcas)
        {
            var r = new string[fim - ini];
            marcas = new List<Marca>[fim - ini];
            var est = new Estado();
            HashSet<string> livres = Livres.GetOrCreateValue(regras);
            for (int i = 0; i < fim; i++)
            {
                string s = ls[i] ?? "";
                char[] tipo, ctx;
                est.Ler(s, out tipo, out ctx);
                if (i < ini) continue;
                if (livres.Contains(s)) { r[i - ini] = s; marcas[i - ini] = new List<Marca>(); continue; }
                bool algum = false;
                var achados = new List<KeyValuePair<Match, Marca>>();
                foreach (RegraConv g in regras)
                    foreach (Match m in g.De.Matches(s))
                    {
                        algum = true;
                        if (m.Length == 0 || !Vale(g.Onde, m, tipo, ctx)) continue;
                        if (achados.Any(a => m.Index < a.Key.Index + a.Key.Length && a.Key.Index < m.Index + m.Length)) continue;
                        string para = g.Tipo == "aviso" ? m.Value : g.Mapa != null ? g.Mapa[m.Value] : m.Result(g.Para);
                        achados.Add(new KeyValuePair<Match, Marca>(m, new Marca { Regra = g, De = m.Value, Para = para }));
                    }
                if (!algum) livres.Add(s);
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
