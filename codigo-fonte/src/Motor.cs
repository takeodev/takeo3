// Take3 - motor do inventario de merge em 3 vias (BASE, ORIGEM e DESTINO). Nao altera nenhum fonte: so le e compara.
// Criado por Takeo.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    internal sealed class Opcoes
    {
        public string Projeto = "", Base = "", Origem = "", Destino = "";
        public string RotuloOrigem = "D6", RotuloDestino = "D13", Modo = "migracao", Titulo = "", PerfilId = "";
        public bool SomentePacote;
        public List<string> Excluir = new List<string>();
        /// <summary>Pasta de dados do projeto (resultados, historico, trabalho).</summary>
        public string PastaProjeto = "";
    }

    internal sealed class Progresso
    {
        public volatile bool Rodando, Concluido;
        public volatile string Fase = "", Erro = "", Relatorio = "", Projeto = "";
        public volatile int Pct;
        public Dictionary<string, object> Resumo;

        public Dictionary<string, object> ParaJson()
        {
            return new Dictionary<string, object>
            {
                { "rodando", Rodando }, { "concluido", Concluido }, { "fase", Fase }, { "pct", Pct }, { "erro", Erro },
                { "relatorio", Relatorio }, { "projeto", Projeto }, { "resumo", Resumo }
            };
        }
    }

    internal sealed class Motor
    {
        // Indices das tres versoes. No relatorio e no CSV, "D6" = origem e "D13" = destino (nomes historicos das colunas).
        const int VB = 0, VO = 1, VD = 2;
        static readonly string[] NomeV = { "base", "d6", "d13" };
        static readonly Encoding Cp1252 = Encoding.GetEncoding(1252);
        static readonly Encoding Utf8Estrito = new UTF8Encoding(false, true);

        sealed class Item
        {
            public string Chave, Rel, Tipo;
            public string[] Caminho = new string[3];
        }

        sealed class Versao
        {
            public string Hash, Enc = "", Eol = "", Ext = "";
            public string[] Linhas;
            public object Lin;
            public double Kb;
        }

        readonly Opcoes op;
        readonly Progresso pr;
        readonly Perfil perfil;
        List<Regex> excluir;
        List<Regex> ignoradas;

        public Motor(Opcoes opcoes, Progresso progresso)
        {
            op = opcoes;
            pr = progresso ?? new Progresso();
            perfil = Perfil.Por(Perfil.Carregar(), op.PerfilId);
            if (perfil == null) throw new Exception("Nenhum perfil de linguagem encontrado em app\\perfis.");
        }

        void Fase(string texto, int pct) { pr.Fase = texto; pr.Pct = pct; }

        public Dictionary<string, object> Executar()
        {
            var raizes = new string[3];
            string[] entradas = { op.Base, op.Origem, op.Destino };
            string[] nomesEnt = { "BASE", "ORIGEM", "DESTINO" };
            for (int v = 0; v < 3; v++)
            {
                InfoPasta inf = Identificador.Pasta(entradas[v], new List<Perfil> { perfil });
                if (inf.Erro.Length > 0) throw new Exception(nomesEnt[v] + ": " + inf.Erro + " (" + entradas[v] + ")");
                raizes[v] = inf.Fontes;
            }
            excluir = op.Excluir.Where(x => x.Trim().Length > 0).Select(x => Util.Curinga(x.Trim())).ToList();
            ignoradas = perfil.PastasIgnoradas.Select(x => new Regex(@"\\" + Regex.Escape(x) + @"\\", RegexOptions.IgnoreCase)).ToList();

            // 1) Lista os arquivos das tres versoes, agrupando telas (.xfm/.dfm/.fmx) pelo mesmo nome.
            var itens = new Dictionary<string, Item>(StringComparer.Ordinal);
            for (int v = 0; v < 3; v++)
            {
                Fase("Lendo a pasta " + nomesEnt[v], 2 + v * 3);
                string r = raizes[v];
                var arquivos = Directory.EnumerateFiles(r, "*", SearchOption.AllDirectories).ToList();
                arquivos.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (string f in arquivos)
                {
                    string rel = f.Substring(r.Length + 1);
                    if (ignoradas.Any(x => x.IsMatch("\\" + rel))) continue;
                    if (excluir.Any(x => x.IsMatch(rel))) continue;
                    string ext = Path.GetExtension(f);
                    string tipo = perfil.Tipo(ext);
                    string chave = rel.ToLowerInvariant();
                    if (tipo == "form") chave = (rel.Substring(0, rel.Length - ext.Length) + "._form_").ToLowerInvariant();
                    Item it;
                    if (!itens.TryGetValue(chave, out it)) { it = new Item { Chave = chave, Rel = rel, Tipo = tipo }; itens.Add(chave, it); }
                    it.Caminho[v] = f; // mesma tela em dois formatos na mesma versao: vale a ultima (ordem alfabetica)
                }
            }

            // 2) Compara e classifica.
            string pastaRes = Path.Combine(op.PastaProjeto, "resultados");
            string pastaMerge = Path.Combine(op.PastaProjeto, "trabalho", "merge");
            if (Directory.Exists(pastaMerge)) Directory.Delete(pastaMerge, true);
            Directory.CreateDirectory(pastaRes);
            var chaves = itens.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList();
            var linhas = new List<Dictionary<string, object>>();
            for (int i = 0; i < chaves.Count; i++)
            {
                if (i % 10 == 0) Fase("Comparando " + (i + 1) + " de " + chaves.Count, 12 + (int)(78.0 * i / Math.Max(1, chaves.Count)));
                linhas.Add(Classificar(itens[chaves[i]], pastaMerge));
            }

            // 3) Gera CSV, historico e relatorio.
            Fase("Gerando o relatório", 92);
            return Saidas(linhas, raizes, pastaRes);
        }

        Versao Ler(string caminho, ref string tipo)
        {
            var fi = new FileInfo(caminho);
            var v = new Versao { Ext = fi.Extension.ToLowerInvariant(), Kb = Math.Round(fi.Length / 1024.0, 1) };
            byte[] b = File.ReadAllBytes(caminho);
            if (tipo == "texto?") tipo = Array.IndexOf(b, (byte)0, 0, Math.Min(b.Length, 8000)) >= 0 ? "binario" : "texto";
            if (tipo != "texto" && tipo != "form")
            {
                v.Hash = Util.Sha1(b);
                v.Lin = "";
                return v;
            }
            string s;
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { v.Enc = "utf8bom"; s = Util.Utf8.GetString(b, 3, b.Length - 3); }
            else if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) { v.Enc = "utf16"; s = Encoding.Unicode.GetString(b, 2, b.Length - 2); }
            else
            {
                try { s = Utf8Estrito.GetString(b); v.Enc = s.Any(c => c > 127) ? "utf8" : "ascii"; }
                catch (DecoderFallbackException) { s = Cp1252.GetString(b); v.Enc = "cp1252"; }
            }
            v.Eol = s.Contains("\r\n") ? "CRLF" : s.Contains("\n") ? "LF" : "-";
            // Normaliza: fim de linha unico, sem espacos no fim das linhas e sem linhas vazias no fim do arquivo.
            string[] ls = s.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < ls.Length; i++) ls[i] = ls[i].TrimEnd(' ', '\t');
            int n = ls.Length;
            while (n > 0 && ls[n - 1].Length == 0) n--;
            if (n != ls.Length) Array.Resize(ref ls, n);
            v.Linhas = ls;
            v.Lin = ls.Length;
            v.Hash = Util.Sha1(Util.Utf8.GetBytes(string.Join("\n", ls)));
            return v;
        }

        Dictionary<string, object> Classificar(Item e, string pastaMerge)
        {
            var ver = new Versao[3];
            string tipo = e.Tipo;
            for (int v = 0; v < 3; v++) if (e.Caminho[v] != null) ver[v] = Ler(e.Caminho[v], ref tipo);
            e.Tipo = tipo;
            string hb = ver[VB] == null ? null : ver[VB].Hash;
            string h6 = ver[VO] == null ? null : ver[VO].Hash;
            string h13 = ver[VD] == null ? null : ver[VD].Hash;
            string cls = "";
            object d6c = "", d13c = "", conf = "", confLin = "";
            bool texto = tipo == "texto" || tipo == "form";

            if (tipo == "build" || tipo == "lixo") cls = "X-ignorar";
            else if (hb != null && h6 != null && h13 != null)
            {
                if (texto)
                {
                    d6c = hb != h6 ? Diff.ContarAlteradas(ver[VB].Linhas, ver[VO].Linhas) : 0;
                    d13c = hb != h13 ? Diff.ContarAlteradas(ver[VB].Linhas, ver[VD].Linhas) : 0;
                }
                bool formMix = tipo == "form" && ver[VD].Ext != ver[VO].Ext;
                if (hb == h6) cls = "A-sem-mudanca-D6";
                else if (h6 == h13) cls = "A-ja-igual";
                else if (hb == h13) cls = formMix ? "F-form-manual" : "B-so-D6";
                else if (formMix) cls = "F-form-manual";
                else if (!texto) cls = "D-binario-divergente";
                else
                {
                    ResultadoJuncao j = Diff.Juntar(ver[VB].Linhas, ver[VD].Linhas, ver[VO].Linhas, op.RotuloDestino, "BASE", op.RotuloOrigem);
                    string destino = Path.Combine(pastaMerge, e.Rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(destino));
                    File.WriteAllText(destino, string.Join("\r\n", j.Linhas) + "\r\n", Util.Utf8Bom);
                    conf = j.Blocos;
                    confLin = j.LinhasConflito;
                    cls = j.Blocos == 0 ? "C-merge-automatico" : "D-conflito";
                }
            }
            else if (hb == null && h6 != null && h13 == null) cls = "E-novo-D6";
            else if (hb == null && h6 != null && h13 != null) cls = h6 == h13 ? "A-ja-igual" : "E-novo-nos-dois";
            else if (hb == null && h6 == null && h13 != null) cls = "N-so-D13";
            else if (hb != null && h6 == null && h13 != null) cls = op.SomentePacote ? "A-fora-do-pacote" : "R-removido-D6";
            else if (hb != null && h6 != null && h13 == null) cls = hb == h6 ? "R-removido-D13" : "R-removido-D13-mas-mudou-D6";
            else if (hb != null && h6 == null && h13 == null) cls = "R-removido-nos-dois";

            string lado = "";
            if (cls.StartsWith("D-") || cls.StartsWith("C-")) lado = Num(d13c) > Num(d6c) ? "D13" : "D6";
            return new Dictionary<string, object>
            {
                { "Arquivo", e.Rel }, { "Tipo", tipo }, { "Classe", cls },
                { "Base", hb != null }, { "D6", h6 != null }, { "D13", h13 != null }, { "LadoBase", lado },
                { "LinBase", Campo(ver[VB], "Lin") }, { "LinD6", Campo(ver[VO], "Lin") }, { "LinD13", Campo(ver[VD], "Lin") },
                { "MudD6", d6c }, { "MudD13", d13c }, { "Conflitos", conf }, { "LinConflito", confLin },
                { "EncBase", Campo(ver[VB], "Enc") }, { "EncD6", Campo(ver[VO], "Enc") }, { "EncD13", Campo(ver[VD], "Enc") },
                { "EolD6", Campo(ver[VO], "Eol") }, { "EolD13", Campo(ver[VD], "Eol") },
                { "ExtD6", Campo(ver[VO], "Ext") }, { "ExtD13", Campo(ver[VD], "Ext") },
                { "KbD6", Campo(ver[VO], "Kb") }, { "KbD13", Campo(ver[VD], "Kb") }
            };
        }

        static object Campo(Versao v, string c)
        {
            if (v == null) return null;
            switch (c)
            {
                case "Lin": return v.Lin;
                case "Enc": return v.Enc.Length == 0 ? null : v.Enc;
                case "Eol": return v.Eol.Length == 0 ? null : v.Eol;
                case "Ext": return v.Ext;
                default: return v.Kb;
            }
        }

        static int Num(object o) { return o is int ? (int)o : 0; }

        static readonly string[] Colunas =
        {
            "Arquivo", "Tipo", "Classe", "Base", "D6", "D13", "LadoBase", "LinBase", "LinD6", "LinD13", "MudD6", "MudD13", "Conflitos",
            "LinConflito", "EncBase", "EncD6", "EncD13", "EolD6", "EolD13", "ExtD6", "ExtD13", "KbD6", "KbD13"
        };

        static readonly string[] ColunasHist =
        {
            "Data", "Base", "D6", "D13", "Total", "ExigemAcao", "ArquivosConflito", "BlocosConflito", "LinhasConflito", "Relatorio",
            "A", "B", "C", "D", "E", "F", "N", "R", "X", "Metodo"
        };

        /// <summary>Identifica o metodo de comparacao no historico (execucoes antigas, feitas com o Git, ficam sem este campo).</summary>
        public const string Metodo = "diff-minimo";

        static bool ExigeAcao(string cls)
        {
            return cls.Length > 0 && ("BCDEF".IndexOf(cls[0]) >= 0 || cls == "R-removido-D6" || cls == "R-removido-D13-mas-mudou-D6");
        }

        static string NomeVersao(string fontes)
        {
            string leaf = Path.GetFileName(fontes);
            return leaf.Equals("fontes", StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(Path.GetDirectoryName(fontes)) : leaf;
        }

        Dictionary<string, object> Saidas(List<Dictionary<string, object>> linhas, string[] raizes, string pastaRes)
        {
            DateTime agora = DateTime.Now;
            string stamp = agora.ToString("yyyy-MM-dd_HHmm"), st0 = stamp;
            int n = 2;
            while (File.Exists(Path.Combine(pastaRes, "inventario_" + stamp + ".csv"))) stamp = st0 + "_" + (n++);
            string csv = Path.Combine(pastaRes, "inventario_" + stamp + ".csv");
            string html = Path.Combine(pastaRes, "inventario_" + stamp + ".html");

            // Inventario anterior (secao Evolucao).
            var anteriorArq = Directory.GetFiles(pastaRes, "inventario_*.csv").OrderBy(x => Path.GetFileName(x), StringComparer.Ordinal).LastOrDefault();
            Util.GravarCsv(csv, Colunas, linhas.Cast<IDictionary<string, object>>());
            var diff = new List<Dictionary<string, object>>();
            Dictionary<string, object> anterior = null;
            if (anteriorArq != null)
            {
                var prev = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var r in Util.LerCsv(anteriorArq)) if (r.ContainsKey("Arquivo")) prev[r["Arquivo"]] = r;
                anterior = new Dictionary<string, object>
                {
                    { "arquivo", Path.GetFileName(anteriorArq) },
                    { "data", Path.GetFileNameWithoutExtension(anteriorArq).Substring("inventario_".Length) }
                };
                var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var r in linhas)
                {
                    string arq = (string)r["Arquivo"];
                    vistos.Add(arq);
                    Dictionary<string, string> o;
                    string lin = Convert.ToString(r["LinConflito"], CultureInfo.InvariantCulture);
                    if (!prev.TryGetValue(arq, out o))
                        diff.Add(Linha(arq, "(nao existia)", (string)r["Classe"], "", lin));
                    else if (o["Classe"] != (string)r["Classe"] || Valor(o, "LinConflito") != lin)
                        diff.Add(Linha(arq, o["Classe"], (string)r["Classe"], Valor(o, "LinConflito"), lin));
                }
                foreach (var kv in prev)
                    if (!vistos.Contains(kv.Key)) diff.Add(Linha(kv.Value["Arquivo"], kv.Value["Classe"], "(nao existe mais)", Valor(kv.Value, "LinConflito"), ""));
            }

            // Historico: uma linha por execucao.
            string histArq = Path.Combine(op.PastaProjeto, "historico.csv");
            var conf = linhas.Where(r => (string)r["Classe"] == "D-conflito").ToList();
            var h = new Dictionary<string, object>
            {
                { "Data", agora.ToString("yyyy-MM-dd HH:mm") }, { "Base", NomeVersao(raizes[VB]) }, { "D6", NomeVersao(raizes[VO]) },
                { "D13", NomeVersao(raizes[VD]) }, { "Total", linhas.Count },
                { "ExigemAcao", linhas.Count(r => ExigeAcao((string)r["Classe"])) }, { "ArquivosConflito", conf.Count },
                { "BlocosConflito", conf.Sum(r => Num(r["Conflitos"])) }, { "LinhasConflito", conf.Sum(r => Num(r["LinConflito"])) },
                { "Relatorio", Path.GetFileName(html) }
            };
            foreach (char l in "ABCDEFNRX") h[l.ToString()] = linhas.Count(r => ((string)r["Classe"]).Length > 0 && ((string)r["Classe"])[0] == l);
            h["Metodo"] = Metodo;
            var hist = Util.LerCsv(histArq).Where(x => Valor(x, "Relatorio") != (string)h["Relatorio"])
                .Select(x => x.ToDictionary(k => k.Key, k => (object)k.Value)).ToList();
            hist.Add(h);
            Util.GravarCsv(histArq, ColunasHist, hist.Cast<IDictionary<string, object>>());
            var histJs = hist.Select(x => x.ToDictionary(k => k.Key, k => (object)Convert.ToString(k.Value, CultureInfo.InvariantCulture))).ToList();

            // Relatorio HTML (arquivo unico, com imagens embutidas: abre em qualquer micro, sem o Take3).
            string leia = Path.Combine(App.PastaApp, "LEIA-ME.txt");
            string guia = "";
            if (op.Modo == "migracao")
            {
                string g = Path.Combine(op.PastaProjeto, "guia-adaptacao.html");
                if (!File.Exists(g)) g = perfil.GuiaCaminho();
                if (g.Length > 0 && File.Exists(g)) guia = File.ReadAllText(g, Encoding.UTF8);
            }
            var info = new Dictionary<string, object>
            {
                { "gerado", agora.ToString("dd/MM/yyyy HH:mm") }, { "base", NomeVersao(raizes[VB]) }, { "d6", NomeVersao(raizes[VO]) },
                { "d13", NomeVersao(raizes[VD]) }, { "readme", File.Exists(leia) ? File.ReadAllText(leia, Encoding.UTF8) : "" },
                { "anterior", anterior }, { "projeto", op.Projeto }, { "rotO", op.RotuloOrigem }, { "rotD", op.RotuloDestino },
                { "modo", op.Modo }, { "pacote", op.SomentePacote }, { "titulo", op.Titulo }, { "perfil", perfil.Nome },
                { "temGuia", guia.Length > 0 }, { "versaoTake3", App.Versao },
                { "pastaDados", "dados\\projetos\\" + Path.GetFileName(op.PastaProjeto) },
                { "icone", Img("take3-256.png", "image/png") }, { "logo", Img("logo.png", "image/png") }, { "logoEscuro", Img("logo-escuro.png", "image/png") },
                { "avatar", Img("avatar.jpg", "image/jpeg") }, { "foto", Img("foto.jpg", "image/jpeg") }
            };
            string tpl = File.ReadAllText(Path.Combine(App.PastaWeb, "relatorio_modelo.html"), Encoding.UTF8);
            tpl = tpl.Replace("/*__DADOS__*/[]", Util.JsonScript(linhas)).Replace("/*__INFO__*/{}", Util.JsonScript(info))
                .Replace("/*__HIST__*/[]", Util.JsonScript(histJs)).Replace("/*__DIFF__*/[]", Util.JsonScript(diff))
                .Replace("<!--__GUIA__-->", guia)
                .Replace("/*__TOUR__*/", File.ReadAllText(Path.Combine(App.PastaWeb, "tour.js"), Encoding.UTF8));
            Util.GravarTexto(html, tpl, Util.Utf8);

            var resumo = new Dictionary<string, object>(h);
            resumo["Csv"] = Path.GetFileName(csv);
            return resumo;
        }

        static string Valor(Dictionary<string, string> d, string k) { string v; return d.TryGetValue(k, out v) ? v : ""; }

        static Dictionary<string, object> Linha(string arq, string antes, string agora, string linAntes, string linAgora)
        {
            return new Dictionary<string, object> { { "Arquivo", arq }, { "Antes", antes }, { "Agora", agora }, { "LinAntes", linAntes }, { "LinAgora", linAgora } };
        }

        static string Img(string nome, string mime)
        {
            string f = Path.Combine(App.PastaWeb, "assets", nome);
            return File.Exists(f) ? "data:" + mime + ";base64," + Convert.ToBase64String(File.ReadAllBytes(f)) : "";
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
