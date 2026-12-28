// Take3 - monta o relatorio HTML na hora, a partir do CSV e dos dados da execucao (inventario_*.json).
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
    /// <summary>
    /// Cada execucao guarda so o CSV (os dados) e um JSON pequeno (pastas e opcoes usadas). O HTML e montado ao abrir, sempre com o
    /// modelo atual: melhorias visuais valem para os inventarios antigos e o historico ocupa pouco espaco.
    /// </summary>
    internal static class Relatorio
    {
        static readonly string[] Bools = { "Base", "D6", "D13" };
        static readonly string[] Inteiros = { "LinBase", "LinD6", "LinD13", "MudD6", "MudD13", "Conflitos", "LinConflito" };
        static readonly string[] Decimais = { "KbD6", "KbD13" };
        static readonly CultureInfo PtBr = new CultureInfo("pt-BR");

        /// <summary>Nome valido de relatorio: inventario_&lt;data&gt;.html (nunca aceita caminho).</summary>
        public static bool NomeValido(string nome)
        {
            return nome != null && Regex.IsMatch(nome, @"^inventario_[0-9]{4}-[0-9]{2}-[0-9]{2}_[0-9]{4}(_[0-9]+)?\.html$");
        }

        public static string Raiz(string nomeHtml) { return nomeHtml.Substring(0, nomeHtml.Length - 5); }

        public static string ArqCsv(string pastaProjeto, string nomeHtml) { return Path.Combine(pastaProjeto, "resultados", Raiz(nomeHtml) + ".csv"); }

        public static string ArqMeta(string pastaProjeto, string nomeHtml) { return Path.Combine(pastaProjeto, "resultados", Raiz(nomeHtml) + ".json"); }

        /// <summary>Dados da execucao. Execucoes antigas (sem o JSON) usam a linha do historico e a configuracao atual do projeto.</summary>
        public static Dictionary<string, object> Meta(string pastaProjeto, string nomeHtml)
        {
            string arq = ArqMeta(pastaProjeto, nomeHtml);
            if (File.Exists(arq)) return Util.LerJsonArquivo(arq);
            var pj = Util.LerJsonArquivo(Path.Combine(pastaProjeto, "projeto.json"));
            var h = LinhaHistorico(pastaProjeto, nomeHtml) ?? new Dictionary<string, string>();
            Perfil pf = Perfil.Por(Perfil.Carregar(), Util.Str(pj, "perfil"));
            string data = Valor(h, "Data");
            return new Dictionary<string, object>
            {
                { "data", data }, { "gerado", DataBr(data) }, { "projeto", Util.Str(pj, "nome") },
                { "rotO", Padrao(Util.Str(pj, "rotuloOrigem"), "Origem") }, { "rotD", Padrao(Util.Str(pj, "rotuloDestino"), "Destino") },
                { "modo", Util.Str(pj, "modo") }, { "pacote", Util.Bool(pj, "somentePacote") }, { "titulo", Util.Str(pj, "titulo") },
                { "perfilId", Util.Str(pj, "perfil") }, { "perfil", pf == null ? "" : pf.Nome }, { "excluir", Util.Lista(pj, "excluir") },
                { "versoes", new Dictionary<string, object> { { "base", Valor(h, "Base") }, { "d6", Valor(h, "D6") }, { "d13", Valor(h, "D13") } } },
                { "metodo", Valor(h, "Metodo") }, { "antigo", true }
            };
        }

        public static Dictionary<string, string> LinhaHistorico(string pastaProjeto, string nomeHtml)
        {
            return Util.LerCsv(Path.Combine(pastaProjeto, "historico.csv")).FirstOrDefault(x => Valor(x, "Relatorio") == nomeHtml);
        }

        /// <summary>Monta o relatorio completo (HTML unico, abre sem o Take3). Devolve null se a execucao nao tem CSV.</summary>
        public static string Montar(string pastaProjeto, string nomeHtml)
        {
            string pastaRes = Path.Combine(pastaProjeto, "resultados");
            string csv = ArqCsv(pastaProjeto, nomeHtml);
            if (!File.Exists(csv)) return null;
            var meta = Meta(pastaProjeto, nomeHtml);
            var pj = Util.LerJsonArquivo(Path.Combine(pastaProjeto, "projeto.json"));
            var atual = Util.LerCsv(csv);
            var dados = atual.Select(Tipar).ToList();

            // Evolucao: compara com o inventario anterior a este (pela data no nome do arquivo).
            string nomeCsv = Path.GetFileName(csv);
            string anteriorArq = Directory.GetFiles(pastaRes, "inventario_*.csv").Select(Path.GetFileName)
                .Where(x => string.CompareOrdinal(x, nomeCsv) < 0).OrderBy(x => x, StringComparer.Ordinal).LastOrDefault();
            var diff = new List<Dictionary<string, object>>();
            Dictionary<string, object> anterior = null;
            if (anteriorArq != null)
            {
                var excluir = Util.Lista(meta, "excluir").Where(x => x.Trim().Length > 0).Select(x => Util.Curinga(x.Trim())).ToList();
                var prev = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var r in Util.LerCsv(Path.Combine(pastaRes, anteriorArq))) if (r.ContainsKey("Arquivo")) prev[r["Arquivo"]] = r;
                anterior = new Dictionary<string, object>
                {
                    { "arquivo", anteriorArq }, { "data", Path.GetFileNameWithoutExtension(anteriorArq).Substring("inventario_".Length) }
                };
                var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var r in atual)
                {
                    string arq = Valor(r, "Arquivo"), cls = Valor(r, "Classe"), lin = Valor(r, "LinConflito");
                    vistos.Add(arq);
                    Dictionary<string, string> o;
                    if (!prev.TryGetValue(arq, out o)) diff.Add(Linha(arq, "(nao existia)", cls, "", lin));
                    else if (Valor(o, "Classe") != cls || Valor(o, "LinConflito") != lin) diff.Add(Linha(arq, Valor(o, "Classe"), cls, Valor(o, "LinConflito"), lin));
                }
                // Arquivo que sumiu porque passou a ficar fora da comparacao nao foi "resolvido": vai marcado como "(ignorado)".
                foreach (var kv in prev)
                    if (!vistos.Contains(kv.Key))
                        diff.Add(Linha(Valor(kv.Value, "Arquivo"), Valor(kv.Value, "Classe"),
                            excluir.Any(x => x.IsMatch(kv.Key)) ? "(ignorado)" : "(nao existe mais)", Valor(kv.Value, "LinConflito"), ""));
            }

            // Historico ate esta execucao (o relatorio de uma execucao antiga nao mostra as seguintes).
            var hist = Util.LerCsv(Path.Combine(pastaProjeto, "historico.csv"));
            int ate = hist.FindIndex(x => Valor(x, "Relatorio") == nomeHtml);
            if (ate >= 0) hist = hist.Take(ate + 1).ToList();
            var histJs = hist.Select(x => x.ToDictionary(k => k.Key, k => (object)k.Value)).ToList();

            string modo = Util.Str(meta, "modo");
            string guia = "";
            if (modo == "migracao")
            {
                string g = Path.Combine(pastaProjeto, "guia-adaptacao.html");
                if (!File.Exists(g))
                {
                    Perfil pf = Perfil.Por(Perfil.Carregar(), Util.Str(meta, "perfilId"));
                    g = pf == null ? "" : pf.GuiaCaminho();
                }
                if (g.Length > 0 && File.Exists(g)) guia = File.ReadAllText(g, Encoding.UTF8);
            }
            var ver = Util.Obj(meta, "versoes");
            string leia = Path.Combine(App.PastaApp, "LEIA-ME.txt");
            // "Fora da comparacao" do relatorio parte da configuracao atual do projeto (e ela que vale no proximo inventario).
            var excluirAtual = pj.ContainsKey("excluir") ? Util.Lista(pj, "excluir") : Util.Lista(meta, "excluir");
            var info = new Dictionary<string, object>
            {
                { "gerado", Util.Str(meta, "gerado") }, { "base", Util.Str(ver, "base") }, { "d6", Util.Str(ver, "d6") }, { "d13", Util.Str(ver, "d13") },
                { "readme", File.Exists(leia) ? File.ReadAllText(leia, Encoding.UTF8) : "" }, { "anterior", anterior },
                { "projeto", Util.Str(pj, "nome").Length > 0 ? Util.Str(pj, "nome") : Util.Str(meta, "projeto") },
                { "rotO", Util.Str(meta, "rotO") }, { "rotD", Util.Str(meta, "rotD") }, { "modo", modo }, { "pacote", Util.Bool(meta, "pacote") },
                { "titulo", Util.Str(meta, "titulo") }, { "perfil", Util.Str(meta, "perfil") }, { "temGuia", guia.Length > 0 },
                { "versaoTake3", App.Versao }, { "excluir", excluirAtual }, { "refeito", Util.Str(meta, "refeito") },
                { "relatorio", nomeHtml },
                { "pastaDados", "dados\\projetos\\" + Path.GetFileName(pastaProjeto) },
                { "icone", Img("take3-256.png", "image/png") }, { "logo", Img("logo.png", "image/png") }, { "logoEscuro", Img("logo-escuro.png", "image/png") },
                { "avatar", Img("avatar.jpg", "image/jpeg") }, { "foto", Img("foto.jpg", "image/jpeg") }
            };
            var cam = Util.Obj(meta, "caminhos");
            if (cam.Count > 0) info["caminhos"] = cam;

            string tpl = File.ReadAllText(Path.Combine(App.PastaWeb, "relatorio_modelo.html"), Encoding.UTF8);
            return tpl.Replace("/*__DADOS__*/[]", Util.JsonScript(dados)).Replace("/*__INFO__*/{}", Util.JsonScript(info))
                .Replace("/*__HIST__*/[]", Util.JsonScript(histJs)).Replace("/*__DIFF__*/[]", Util.JsonScript(diff))
                .Replace("<!--__GUIA__-->", guia)
                .Replace("/*__TOUR__*/", File.ReadAllText(Path.Combine(App.PastaWeb, "tour.js"), Encoding.UTF8));
        }

        /// <summary>Linha do CSV com os tipos do inventario (numeros, verdadeiro/falso e vazios como null).</summary>
        static Dictionary<string, object> Tipar(Dictionary<string, string> r)
        {
            var d = new Dictionary<string, object>();
            foreach (var kv in r)
            {
                string v = kv.Value ?? "";
                object o = v;
                int i;
                double x;
                if (Bools.Contains(kv.Key)) o = v.Equals("True", StringComparison.OrdinalIgnoreCase);
                else if (Inteiros.Contains(kv.Key)) o = int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i) ? (object)i : v;
                else if (Decimais.Contains(kv.Key)) o = double.TryParse(v, NumberStyles.Float, PtBr, out x) ? (object)x : null;
                else if (v.Length == 0 && kv.Key != "Arquivo" && kv.Key != "Classe" && kv.Key != "Tipo" && kv.Key != "LadoBase") o = null;
                d[kv.Key] = o;
            }
            return d;
        }

        public static string DataBr(string data)
        {
            DateTime d;
            return DateTime.TryParseExact(data, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d.ToString("dd/MM/yyyy HH:mm") : data;
        }

        static string Padrao(string v, string p) { return v.Trim().Length == 0 ? p : v.Trim(); }

        static string Valor(Dictionary<string, string> d, string k) { string v; return d.TryGetValue(k, out v) ? v ?? "" : ""; }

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
