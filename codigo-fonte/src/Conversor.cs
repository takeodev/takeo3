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
        /// <summary>Linhas iguais ou muito parecidas nos dois lados (destino, origem): usar os dois repetiria a instrucao.</summary>
        public List<string[]> Parecidas = new List<string[]>();
        /// <summary>Os dois lados so acrescentaram: a sugestao e o destino seguido da origem, e a ordem inversa tambem serve.</summary>
        public bool Soma;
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

        /// <summary>Regras do perfil mais as do projeto. No projeto, o mesmo "id" substitui a regra do perfil, no lugar dela ("ativa": false ou "tipo": "desligada" a desliga).</summary>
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
            // Fica no lugar da regra que substitui: onde duas casam, vale a primeira, e editar nao pode mudar essa ordem.
            int pos = r.FindIndex(x => x.Id == n.Id);
            if (pos >= 0) r.RemoveAt(pos); else pos = r.Count;
            if (Desligada(d)) return;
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
            r.Insert(pos, n);
        }

        static bool Desligada(Dictionary<string, object> d) { return Util.Str(d, "tipo") == "desligada" || d.ContainsKey("ativa") && !Util.Bool(d, "ativa"); }

        /// <summary>
        /// Regra criada na tela. "literal": o texto de "de" vale como esta (palavra inteira), nao como expressao regular.
        /// </summary>
        static Dictionary<string, object> Pronta(Dictionary<string, object> q)
        {
            string de = Util.Str(q, "de").Trim(), para = Util.Str(q, "para").Trim(), nome = Util.Str(q, "nome").Trim(), texto = de, troca = para;
            var mapa = Util.Obj(q, "mapa");
            bool literal = Util.Bool(q, "literal") && mapa.Count == 0;
            if (de.Length == 0 && mapa.Count == 0) throw new Exception("Informe o texto a procurar.");
            if (literal)
            {
                para = para.Replace("$", "$$");
                // "Objeto.Metodo" tambem vale em "Tela.Objeto.Metodo". Uma palavra sozinha, nao: depois do ponto ela e membro de outra coisa.
                de = (Letra(de[0]) ? de.IndexOf('.') >= 0 ? @"(?<!\w)" : @"(?<![\w.])" : "") + Regex.Escape(de).Replace("\\ ", "\\s+") + (Letra(de[de.Length - 1]) ? @"\b" : "");
            }
            if (nome.Length == 0) nome = mapa.Count > 0 ? mapa.Keys.First() : texto;
            string id = Regex.Replace(nome.ToLowerInvariant().Normalize(NormalizationForm.FormD), @"\p{M}", "");
            id = Regex.Replace(id, "[^a-z0-9]+", "-").Trim('-');
            var r = new Dictionary<string, object> { { "id", id.Length > 0 ? id : "regra" }, { "nome", nome }, { "tipo", Util.Str(q, "tipo") }, { "onde", Util.Str(q, "onde") },
                { "motivo", Util.Str(q, "motivo").Trim() } };
            if (mapa.Count > 0) { r["mapa"] = mapa; return r; }
            r["de"] = de;
            r["para"] = para;
            // O texto como foi digitado, para editar depois.
            if (literal) { r["texto"] = texto; r["troca"] = troca; }
            return r;
        }

        static bool Letra(char c) { return char.IsLetterOrDigit(c) || c == '_'; }

        /// <summary>Aplica so a regra nova na linha de exemplo. Se ela nao se aplica, "motivo" diz por que.</summary>
        public static Dictionary<string, object> Testar(Dictionary<string, object> q)
        {
            var l = new List<RegraConv>();
            Incluir(l, Pronta(q), "regra nova");
            // No contexto "uses" ou "registro", a linha de exemplo sozinha nao basta: entra a linha que abre o contexto.
            string onde = Util.Str(q, "onde"), abre = onde == "uses" ? "uses" : onde == "registro" ? "x = packed record" : "", linha = Util.Str(q, "linha");
            List<Marca>[] m;
            string r = Converter(new[] { abre, linha }, 1, 2, l, out m)[0];
            bool aplicou = m[0].Count > 0;
            string texto = Util.Bool(q, "literal") && l[0].Mapa == null ? Util.Str(q, "de").Trim() : "";
            return new Dictionary<string, object> { { "resultado", r }, { "aplicou", aplicou }, { "motivo", aplicou ? "" : PorQueNao(l[0], texto, abre, linha) } };
        }

        static string PorQueNao(RegraConv g, string texto, string abre, string linha)
        {
            if (linha.Trim().Length == 0) return "Informe uma linha de teste.";
            Match m = g.De.Match(linha);
            if (!m.Success && texto.Length > 0)
            {
                m = Regex.Match(linha, Regex.Escape(texto).Replace("\\ ", "\\s+"), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (!m.Success) return "O texto não aparece na linha de teste.";
                int a = m.Index, z = m.Index + m.Length;
                if (a > 0 && Letra(linha[a - 1]) || z < linha.Length && Letra(linha[z])) return "O texto é só um pedaço de uma palavra maior. Informe a palavra inteira.";
                while (a > 0 && (Letra(linha[a - 1]) || linha[a - 1] == '.')) a--;
                return "O texto vem depois de um ponto, então é de outro objeto. Informe também o que vem antes: \"" + linha.Substring(a, z - a) + "\".";
            }
            if (!m.Success) return "Nada na linha de teste casa com a regra.";
            char[] tipo, ctx;
            var est = new Estado();
            est.Ler(abre, out tipo, out ctx);
            est.Ler(linha, out tipo, out ctx);
            char t = tipo[m.Index];
            if (g.Onde == "diretiva") return "O texto não está em uma diretiva de compilação.";
            return t == 'x' ? "O texto está em um comentário, onde as regras não valem." : t == 't' ? "O texto está entre aspas, onde as regras não valem."
                : t == 'd' ? "O texto está em uma diretiva: escolha \"Diretiva de compilação\" em Onde." : "O texto não está no lugar escolhido em Onde.";
        }

        /// <summary>Acrescenta as regras ao conversao.json do projeto, com um backup do arquivo atual.</summary>
        public static void Criar(Perfil perfil, string pastaProjeto, params Dictionary<string, object>[] qs)
        {
            Dictionary<string, object> j;
            List<Dictionary<string, object>> lista = DoProjeto(pastaProjeto, out j);
            var usados = new HashSet<string>(lista.Concat(Cruas(perfil.Pasta)).Select(x => Util.Str(x, "id")), StringComparer.OrdinalIgnoreCase);
            foreach (var q in qs)
            {
                var nova = Pronta(q);
                Incluir(new List<RegraConv>(), nova, "regra nova");
                string id = Util.Str(nova, "id");
                for (int n = 2; !usados.Add(Util.Str(nova, "id")); n++) nova["id"] = id + "-" + n;
                lista.Add(nova);
            }
            GravarRegras(pastaProjeto, j, lista);
        }

        /// <summary>As regras atuais mais as novas, na ordem em que ficariam se fossem criadas. Nada e gravado.</summary>
        internal static List<RegraConv> Com(List<RegraConv> regras, IEnumerable<Dictionary<string, object>> novas)
        {
            List<RegraConv> r = regras.ToList();
            int n = 0;
            foreach (var q in novas)
            {
                var x = Pronta(q);
                x["id"] = "nova:" + n++;
                Incluir(r, x, "regra nova");
            }
            return r;
        }

        /// <summary>
        /// Uma copia da lista para cada thread: o cache de linhas sem regra (Livres) e por lista e nao aceita uso simultaneo.
        /// </summary>
        internal static System.Threading.ThreadLocal<List<RegraConv>> PorThread(List<RegraConv> regras)
        {
            return new System.Threading.ThreadLocal<List<RegraConv>>(() => regras.ToList());
        }

        /// <summary>So o codigo: comentarios, diretivas e o conteudo dos textos viram espacos, sem mudar as posicoes.</summary>
        internal static string[] SoCodigo(string[] ls)
        {
            var est = new Estado();
            return ls.Select(s =>
            {
                char[] tipo, ctx, r = (s ?? "").ToCharArray();
                est.Ler(s ?? "", out tipo, out ctx);
                for (int k = 0; k < r.Length; k++) if (tipo[k] != 'c' && !(tipo[k] == 't' && r[k] == '\'')) r[k] = ' ';
                return new string(r);
            }).ToArray();
        }

        internal static string[] Convertidas(string[] ls, List<RegraConv> regras)
        {
            List<Marca>[] m;
            return Converter(ls, 0, ls.Length, regras, out m);
        }

        // ---------- regras do projeto: listar, editar, ligar, desligar e excluir ----------
        // O conversao.json do perfil nunca e alterado: mudar uma regra geral grava, no projeto, uma com o mesmo id.
        static List<Dictionary<string, object>> Cruas(string pasta)
        {
            string arq = Path.Combine(pasta, ArqRegras);
            return File.Exists(arq) ? Util.ListaObj(Util.LerJsonArquivo(arq), "regras") : new List<Dictionary<string, object>>();
        }

        static List<Dictionary<string, object>> DoProjeto(string pastaProjeto, out Dictionary<string, object> arquivo)
        {
            string arq = Path.Combine(pastaProjeto, ArqRegras);
            // LerJson (e nao LerJsonArquivo): arquivo com erro precisa parar aqui, e nao ser trocado por um vazio.
            arquivo = File.Exists(arq) ? Util.LerJson(File.ReadAllText(arq, Encoding.UTF8)) : new Dictionary<string, object>();
            return Util.ListaObj(arquivo, "regras");
        }

        static void GravarRegras(string pastaProjeto, Dictionary<string, object> j, List<Dictionary<string, object>> lista)
        {
            string arq = Path.Combine(pastaProjeto, ArqRegras);
            if (File.Exists(arq)) Comparador.Guardar(pastaProjeto, "projeto", pastaProjeto, arq);
            // Uma regra por linha, para continuar facil de editar a mao.
            var sb = new StringBuilder("{\r\n");
            foreach (var k in j.Where(x => x.Key != "regras")) sb.Append("  ").Append(Legivel(k.Key)).Append(": ").Append(Legivel(k.Value)).Append(",\r\n");
            sb.Append("  \"regras\": [\r\n    ").Append(string.Join(",\r\n    ", lista.Select(Legivel))).Append("\r\n  ]\r\n}\r\n");
            Util.GravarTexto(arq, sb.ToString(), Util.Utf8);
        }

        static Dictionary<string, object> DoId(List<Dictionary<string, object>> l, string id) { return l.LastOrDefault(x => Util.Str(x, "id") == id); }

        static bool TemConteudo(Dictionary<string, object> d) { return d != null && (Util.Str(d, "de").Length > 0 || Util.Obj(d, "mapa").Count > 0); }

        /// <summary>Todas as regras, com a situacao no projeto: "geral" (vem do perfil), "alterada" (geral mudada no projeto), "ativa" e "excluida".</summary>
        public static List<Dictionary<string, object>> Listar(Perfil perfil, string pastaProjeto)
        {
            Dictionary<string, object> j;
            List<Dictionary<string, object>> gerais = Cruas(perfil.Pasta), projeto = DoProjeto(pastaProjeto, out j);
            Func<Dictionary<string, object>, Dictionary<string, object>, Dictionary<string, object>> item = (g, p) =>
            {
                Dictionary<string, object> v = TemConteudo(p) || g == null ? p : g;
                string tipo = Util.Str(v, "tipo");
                return new Dictionary<string, object>
                {
                    { "id", Util.Str(v, "id") }, { "nome", Util.Str(v, "nome") }, { "tipo", tipo == "desligada" ? "destaque" : tipo }, { "onde", Util.Str(v, "onde") },
                    { "motivo", Util.Str(v, "motivo") }, { "literal", v.ContainsKey("texto") }, { "de", Util.Str(v, v.ContainsKey("texto") ? "texto" : "de") },
                    { "para", Util.Str(v, v.ContainsKey("texto") ? "troca" : "para") }, { "mapa", Util.Obj(v, "mapa") }, { "geral", g != null },
                    { "alterada", g != null && TemConteudo(p) }, { "ativa", !Desligada(p ?? g) }, { "excluida", g != null && p != null && Util.Bool(p, "excluida") }
                };
            };
            return projeto.Where(p => DoId(gerais, Util.Str(p, "id")) == null && TemConteudo(p)).Select(p => item(null, p))
                .Concat(gerais.Select(g => item(g, DoId(projeto, Util.Str(g, "id"))))).ToList();
        }

        /// <summary>
        /// Muda uma regra so neste projeto. acao: gravar (dados em q), ligar, desligar, excluir ou restaurar (a regra geral volta a valer como no perfil).
        /// </summary>
        public static void Mudar(Perfil perfil, string pastaProjeto, string id, string acao, Dictionary<string, object> q)
        {
            Dictionary<string, object> j;
            List<Dictionary<string, object>> lista = DoProjeto(pastaProjeto, out j);
            Dictionary<string, object> geral = DoId(Cruas(perfil.Pasta), id), atual = DoId(lista, id), nova = null;
            if (id.Length == 0 || geral == null && atual == null) throw new Exception("Regra não encontrada. Atualize a página.");
            if (acao == "gravar")
            {
                nova = Pronta(q);
                nova["id"] = id;
                Incluir(new List<RegraConv>(), nova, "regra");
                if (Desligada(atual ?? geral)) nova["ativa"] = false;
            }
            else if (acao == "ligar" || acao == "desligar")
            {
                bool liga = acao == "ligar";
                if (TemConteudo(atual) || geral == null || liga && Desligada(geral))
                {
                    nova = new Dictionary<string, object>(TemConteudo(atual) ? atual : geral);
                    if (Util.Str(nova, "tipo") == "desligada") nova["tipo"] = "destaque"; // o tipo original se perdeu: na duvida, pede conferencia
                    nova.Remove("ativa");
                    nova.Remove("excluida");
                    if (!liga) nova["ativa"] = false;
                }
                else if (!liga) nova = new Dictionary<string, object> { { "id", id }, { "ativa", false } };
            }
            else if (acao == "excluir") { if (geral != null) nova = new Dictionary<string, object> { { "id", id }, { "ativa", false }, { "excluida", true } }; }
            else if (acao != "restaurar" || geral == null) throw new Exception("Ação inválida para esta regra.");

            int pos = lista.FindIndex(x => Util.Str(x, "id") == id);
            lista.RemoveAll(x => Util.Str(x, "id") == id);
            if (nova != null) lista.Insert(pos < 0 ? lista.Count : Math.Min(pos, lista.Count), nova);
            GravarRegras(pastaProjeto, j, lista);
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
                    { "base", x.Base }, { "origem", x.Origem }, { "sugestao", x.Sugestao }, { "repetido", x.Repetido }, { "parecidas", x.Parecidas }, { "soma", x.Soma } }).ToList() },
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
            List<Marca>[] mb, mo;
            string[] cb = Converter(b, b0, b1, regras, out mb), co = Converter(o, i0, i1, regras, out mo);
            string[] kcb = Aparar(cb), kco = Aparar(co), kcd = ChavesDestino(regras, d, j0, j1, kcb, kco);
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
                if (k.Tipo == 'd' || k.Tipo == 'i' || k.Tipo == 'c' && Incluido(k, kcb, kcd, kco)) { for (int n = k.D0; n < k.D1; n++) r.Linhas.Add(d[j0 + n]); continue; }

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
                c.Parecidas = Repetidas(k, kcd, kco, c);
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

        static string[] ChavesDestino(List<RegraConv> regras, string[] d, int j0, int j1, string[] kcb, string[] kco)
        {
            string[] kcd = Aparar(d.Skip(j0).Take(j1 - j0).ToArray());
            if (regras.Count == 0) return kcd;
            // O destino pode ainda ter linhas sem converter. Compara a versao convertida delas so quando e ela que existe na base ou na origem.
            List<Marca>[] md;
            var ja = new HashSet<string>(kcb.Concat(kco), StringComparer.Ordinal);
            string[] conv = Aparar(Converter(d, j0, j1, regras, out md));
            for (int k = 0; k < kcd.Length; k++) if (!ja.Contains(kcd[k]) && ja.Contains(conv[k])) kcd[k] = conv[k];
            return kcd;
        }

        /// <summary>Os mesmos blocos da juncao do arquivo inteiro, com a base convertida (cb) e as chaves de comparacao da base e do destino.</summary>
        internal static List<Bloco> Blocos(List<RegraConv> regras, string[] b, string[] o, string[] d, out string[] cb, out string[] kb, out string[] kd)
        {
            List<Marca>[] m;
            cb = Converter(b, 0, b.Length, regras, out m);
            kb = Aparar(cb);
            string[] ko = Aparar(Converter(o, 0, o.Length, regras, out m));
            kd = ChavesDestino(regras, d, 0, d.Length, kb, ko);
            var mapa = new Dictionary<string, int>(StringComparer.Ordinal);
            return Diff.Blocos(Diff.Codificar(kb, mapa), Diff.Codificar(kd, mapa), Diff.Codificar(ko, mapa));
        }

        /// <summary>Linhas que sao so comentario, contando os de varias linhas.</summary>
        internal static bool[] Comentadas(string[] ls)
        {
            var est = new Estado();
            return ls.Select(s =>
            {
                char[] tipo, ctx;
                est.Ler(s ?? "", out tipo, out ctx);
                bool algum = false;
                for (int k = 0; k < tipo.Length; k++) if (s[k] != ' ' && s[k] != '\t') { if (tipo[k] != 'x') return false; algum = true; }
                return algum;
            }).ToArray();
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
        /// nao contam como remocao nem acrescimo. Se a base nao tinha nada e os dois lados acrescentaram linhas sem semelhanca, entram as duas partes.
        /// </summary>
        static List<string> Sugerir(Bloco k, string[] kb, string[] kd, string[] ko, Decisao c)
        {
            if (k.Repetido) return null;
            string[] b = Cheias(kb, k.B0, k.B1), d = Cheias(kd, k.D0, k.D1), o = Cheias(ko, k.O0, k.O1);
            if (b.Length == 0 && d.Length > 0 && o.Length > 0)
            {
                c.Soma = c.Parecidas.Count == 0;
                return c.Soma ? c.Destino.Concat(c.Origem).ToList() : null;
            }
            bool deD = Contem(d, b) && Contem(b, o), deO = Contem(o, b) && Contem(b, d);
            if (!deD && !deO) return null;
            string[] mais = deD ? kd.Skip(k.D0).Take(k.D1 - k.D0).ToArray() : ko.Skip(k.O0).Take(k.O1 - k.O0).ToArray();
            int[] naBase = Diff.Correspondencia(b, mais);
            var fica = new HashSet<int>(Diff.Correspondencia(b, deD ? o : d));
            // A base precisa caber inteira no lado que acrescentou, na mesma ordem, para saber o que cada linha e.
            if (naBase.Count(x => x >= 0) != b.Length || fica.Contains(-1)) return null;
            return (deD ? c.Destino : c.Origem).Where((s, n) => naBase[n] < 0 || fica.Contains(naBase[n])).ToList();
        }

        /// <summary>
        /// O destino ja tem a juncao dos dois lados, como fica depois de gravar a sugestao: tudo o que a origem acrescentou esta nele e nada do que ela
        /// apagou sobrou. Linha do destino parecida com uma apagada pode ser a mesma, alterada: continua conflito.
        /// </summary>
        static bool Incluido(Bloco k, string[] kb, string[] kd, string[] ko)
        {
            if (k.Repetido) return false;
            string[] b = Cheias(kb, k.B0, k.B1), d = Cheias(kd, k.D0, k.D1), o = Cheias(ko, k.O0, k.O1);
            if (Contem(b, o) && Contem(d, o)) // a origem so apagou
            {
                int[] bo = Diff.Correspondencia(o, b), dor = Diff.Correspondencia(o, d);
                string[] apagadas = b.Where((s, n) => bo[n] < 0).ToArray();
                return !d.Where((s, n) => dor[n] < 0).Any(s => apagadas.Any(a => a == s || Semelhanca(a, s) >= 0.5));
            }
            if (Contem(o, b) && Contem(o, d)) // a origem so acrescentou: o que falta no destino precisa ser linha da base, que ele apagou
            {
                int[] ob = Diff.Correspondencia(b, o), od = Diff.Correspondencia(d, o);
                return !o.Where((s, n) => ob[n] < 0 && od[n] < 0).Any();
            }
            return Contem(o, b) && Acrescido(k, kd, ko);
        }

        /// <summary>
        /// A origem so acrescentou, e o destino tem as linhas dela seguidas e na mesma ordem, junto com as que ele proprio acrescentou. So "end;" ou
        /// "begin" nao basta: aparecem em qualquer acrescimo.
        /// </summary>
        static bool Acrescido(Bloco k, string[] kd, string[] ko)
        {
            if (!ko.Skip(k.O0).Take(k.O1 - k.O0).Any(s => Nomes.Matches(s).Cast<Match>().Any(m => !Comuns.Contains(m.Value)))) return false;
            // Quando a linha de antes do trecho e igual a ultima dele, o mesmo acrescimo pode ser lido uma linha acima: tenta tambem assim.
            for (int s = 0; ; s++)
            {
                if (Seguidas(Cheias(kd, k.D0 - s, k.D1), Cheias(ko, k.O0 - s, k.O1 - s))) return true;
                int o = k.O0 - s - 1, d = k.D0 - s - 1;
                if (s >= k.O1 - k.O0 || o < 0 || d < 0 || ko[o] != ko[k.O1 - s - 1] || kd[d] != ko[o]) return false;
            }
        }

        static bool Seguidas(string[] a, string[] b)
        {
            for (int i = 0; i + b.Length <= a.Length; i++)
            {
                int n = 0;
                while (n < b.Length && a[i + n] == b[n]) n++;
                if (n == b.Length) return true;
            }
            return false;
        }

        const int MaxParecidas = 5;

        static List<string[]> Repetidas(Bloco k, string[] kd, string[] ko, Decisao c)
        {
            var r = new List<string[]>();
            for (int n = 0; n < c.Origem.Count && r.Count < MaxParecidas; n++)
            {
                string o = ko[k.O0 + n];
                if (o.Count(char.IsLetterOrDigit) < 6) continue; // "end;", "begin" e afins repetem sempre
                int melhor = -1;
                double nota = 0;
                for (int m = 0; m < c.Destino.Count; m++)
                {
                    string d = kd[k.D0 + m];
                    double s = d == o ? 2 : Semelhanca(d, o);
                    if (s > nota) { nota = s; melhor = m; }
                }
                if (nota >= 0.6) r.Add(new[] { c.Destino[melhor].Trim(), c.Origem[n].Trim() });
            }
            return r;
        }

        static readonly Regex Nomes = new Regex(@"[\p{L}_][\p{L}\p{Nd}_]*", RegexOptions.Compiled);
        internal static readonly HashSet<string> Comuns = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "begin", "end", "if", "then", "else", "for", "to", "do", "while", "and", "or", "not", "var", "const", "true", "false", "nil", "null", "new", "return" };

        /// <summary>Parte dos nomes em comum entre duas linhas, de 0 a 1. Numeros e palavras da linguagem nao contam.</summary>
        static double Semelhanca(string a, string b)
        {
            Func<string, HashSet<string>> nomes = s => new HashSet<string>(Nomes.Matches(s).Cast<Match>().Select(m => m.Value).Where(x => !Comuns.Contains(x)), StringComparer.OrdinalIgnoreCase);
            HashSet<string> x1 = nomes(a), x2 = nomes(b);
            return x1.Count == 0 || x2.Count == 0 ? 0 : 2.0 * x1.Count(x2.Contains) / (x1.Count + x2.Count);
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

        internal static int Coluna(string s)
        {
            int c = 0;
            foreach (char x in s) { if (x == ' ') c++; else if (x == '\t') c = (c / 4 + 1) * 4; else break; }
            return c;
        }

        internal static string Recuar(string s, int n)
        {
            string t = s.TrimStart(' ', '\t');
            return n == 0 || t.Length == 0 ? s : new string(' ', Math.Max(0, Coluna(s) + n)) + t;
        }

        static string[] Aparar(string[] l) { return l.Select(x => (x ?? "").Trim(' ', '\t')).ToArray(); }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
