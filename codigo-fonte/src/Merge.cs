// Take3 - merge assistido do projeto: aplica no destino tudo o que nao conflita, confere o resultado e conclui o merge.
// Criado por Takeo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    internal static class Merge
    {
        static readonly string[] Lados = { "base", "origem", "destino" };

        sealed class Junto
        {
            /// <summary>juntar (texto nas tres versoes), novo (texto que so existe na origem) ou copiar (binario ou tela, copiado como esta).</summary>
            public string Modo;
            public JuncaoConvertida J;
            public string[] Caminho;
            public string HashDestino = "";
            /// <summary>Copiar troca uma versao do destino que tambem mudou.</summary>
            public bool Substitui;

            public int Decisoes { get { return J == null ? 0 : J.Decisoes.Count; } }
            public bool Mudou { get { return J == null || J.Mudou; } }
        }

        static bool Migracao(Dictionary<string, object> cfg) { return Util.Str(cfg, "modo") == "migracao"; }

        static Junto Fazer(Dictionary<string, object> cfg, List<RegraConv> regras, string rel)
        {
            Perfil perfil;
            string[] raizes = Comparador.Raizes(cfg, out perfil);
            string[] c = Enumerable.Range(0, 3).Select(i => Comparador.Local(cfg, raizes, i, rel, perfil, false)).ToArray();
            if (c[1] == null) throw new Exception("O arquivo não existe na origem.");
            if (c[2] == null && c[0] != null) throw new Exception("Apagado no destino: abra a comparação e decida.");
            if (c[2] != null && c[0] == null) throw new Exception("Criado nos dois lados, sem base: abra a comparação e junte.");
            string ext = Path.GetExtension(c[1]).ToLowerInvariant(), tipo = perfil.Tipo(ext);
            var r = new Junto { Caminho = c, HashDestino = Resolvidos.Hash(c[2]) };
            if (tipo == "form" && (c[2] != null ? Path.GetExtension(c[2]).ToLowerInvariant() != ext : Migracao(cfg) && !TemExtensao(raizes[2], ext)))
                throw new Exception("Tela em formato diferente nos dois lados: refaça a alteração no editor da linguagem.");
            if (tipo != "texto" && tipo != "form" && !(tipo == "texto?" && !Comparador.Binario(c[1])))
            {
                r.Modo = "copiar";
                r.Substitui = c[2] != null && Resolvidos.Hash(c[0]) != r.HashDestino;
                return r;
            }
            r.Modo = c[2] == null ? "novo" : "juntar";
            var a = Comparador.Abrir(cfg, rel, false);
            string[][] v = Lados.Select(l => (string[])((Dictionary<string, object>)a[l])["linhas"]).ToArray();
            r.J = Conversor.Juntar(Conversor.RegrasDe(regras, perfil, rel), v[0], v[1], v[2], Rotulo(cfg, "rotuloOrigem", "Origem"),
                "BASE", Rotulo(cfg, "rotuloDestino", "Destino"));
            return r;
        }

        static bool TemExtensao(string raiz, string ext) { return Directory.EnumerateFiles(raiz, "*" + ext, SearchOption.AllDirectories).Any(); }

        static string Rotulo(Dictionary<string, object> cfg, string k, string padrao) { string s = Util.Str(cfg, k); return s.Length > 0 ? s : padrao; }

        /// <summary>O que o merge faria em cada arquivo, sem gravar: trechos aplicados, decisoes pendentes e avisos de conversao.</summary>
        public static List<Dictionary<string, object>> Previa(Dictionary<string, object> cfg, string pastaProjeto, IEnumerable<string> arquivos)
        {
            Perfil perfil = Perfil.Por(Perfil.Carregar(), Util.Str(cfg, "perfil"));
            List<RegraConv> regras = Conversor.Regras(perfil, pastaProjeto);
            return arquivos.Select(rel =>
            {
                // "projeto": arquivo de projeto ou de configuracao, que so entra se o usuario marcar.
                var r = new Dictionary<string, object> { { "arquivo", rel }, { "projeto", ArquivoDeProjeto(cfg, perfil, rel) } };
                try
                {
                    Junto x = Fazer(cfg, regras, rel);
                    r["modo"] = x.Modo;
                    r["aplicados"] = x.J == null ? 0 : x.J.Aplicados;
                    r["decisoes"] = x.Decisoes;
                    r["avisos"] = x.J == null ? 0 : x.J.Marcas.Count(m => Util.Str((Dictionary<string, object>)m, "tipo") != "auto");
                    r["mudou"] = x.Mudou;
                    r["substitui"] = x.Substitui;
                    r["hash"] = x.HashDestino;
                }
                catch (Exception e) { r["erro"] = e.Message; }
                return r;
            }).ToList();
        }

        /// <summary>Na migracao, arquivos de projeto e de configuracao da origem nao servem direto no destino.</summary>
        static bool ArquivoDeProjeto(Dictionary<string, object> cfg, Perfil perfil, string rel)
        {
            if (!Migracao(cfg)) return false;
            string nome = Path.GetFileName(rel), ext = Path.GetExtension(rel).ToLowerInvariant();
            return perfil.ArquivosProjeto.Any(p => Util.Curinga(p).IsMatch(nome)) || perfil.Tipo(ext) == "texto" && perfil.ExtCodigo.Count > 0 && !perfil.ExtCodigo.Contains(ext);
        }

        /// <summary>
        /// Grava no destino, com backup, os arquivos sem decisao pendente. "arquivos": pares caminho e hash do destino visto na previa; se o destino
        /// mudou desde entao, o arquivo nao e gravado. A origem nunca e alterada.
        /// </summary>
        public static List<Dictionary<string, object>> Aplicar(Dictionary<string, object> cfg, string pastaProjeto, IEnumerable<KeyValuePair<string, string>> arquivos)
        {
            List<RegraConv> regras = Conversor.Regras(Perfil.Por(Perfil.Carregar(), Util.Str(cfg, "perfil")), pastaProjeto);
            return arquivos.Select(a =>
            {
                var r = new Dictionary<string, object> { { "arquivo", a.Key }, { "gravado", false } };
                try
                {
                    Junto x = Fazer(cfg, regras, a.Key);
                    r["decisoes"] = x.Decisoes;
                    if (x.HashDestino != a.Value) throw new Exception("O destino mudou depois da prévia. Abra a prévia de novo.");
                    if (x.Decisoes > 0 || !x.Mudou) return r;
                    // Copia exata quando nao ha o que converter; senao grava o texto juntado, na codificacao do destino (ou da origem, se for novo).
                    r["backup"] = x.Modo == "copiar" || x.Modo == "novo" && x.J.Marcas.Count == 0 ? Copiar(cfg, pastaProjeto, a.Key, x.Caminho[1])
                        : Util.Str(Comparador.Gravar(cfg, pastaProjeto, a.Key, "destino", x.J.Linhas, a.Value), "backup");
                    r["gravado"] = true;
                    r["modo"] = x.Modo;
                    r["aplicados"] = x.J == null ? 0 : x.J.Aplicados;
                }
                catch (Exception e) { r["erro"] = e.Message; }
                return r;
            }).ToList();
        }

        static string Copiar(Dictionary<string, object> cfg, string pastaProjeto, string rel, string origem)
        {
            Perfil perfil;
            string[] raizes = Comparador.Raizes(cfg, out perfil);
            string f = Comparador.Local(cfg, raizes, 2, rel, perfil, true), backup = "", tmp = f + ".take3tmp";
            if (File.Exists(f)) backup = Comparador.Guardar(pastaProjeto, "destino", raizes[2], f);
            else Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.Copy(origem, tmp, true);
            File.SetAttributes(tmp, FileAttributes.Normal);
            if (File.Exists(f)) File.Replace(tmp, f, null);
            else File.Move(tmp, f);
            return backup;
        }

        /// <summary>
        /// Merge sem painel (Take3.exe --merge): os arquivos do ultimo inventario que so dependem de copiar ou juntar. Grava os sem decisao, se
        /// pedido, e devolve so o que ficou pendente, com as versoes de cada trecho.
        /// </summary>
        public static Dictionary<string, object> SemPainel(Dictionary<string, object> cfg, string pastaProjeto, List<Dictionary<string, string>> inventario, bool gravar)
        {
            List<RegraConv> regras = Conversor.Regras(Perfil.Por(Perfil.Carregar(), Util.Str(cfg, "perfil")), pastaProjeto);
            var alvo = inventario.Where(r => Motor.ExigeAcao(r["Classe"])).ToList();
            var pendentes = new List<object>();
            var prontos = new List<KeyValuePair<string, string>>();
            foreach (var p in Previa(cfg, pastaProjeto, alvo.Select(r => r["Arquivo"])))
            {
                string rel = Util.Str(p, "arquivo"), motivo = Util.Str(p, "erro");
                if (motivo.Length == 0 && Util.Bool(p, "projeto")) motivo = "Arquivo de projeto ou configuração: confira à mão.";
                if (motivo.Length == 0 && Util.Bool(p, "substitui")) motivo = "Binário alterado nos dois lados: escolha a versão.";
                bool decide = motivo.Length == 0 && Util.Str(p, "decisoes") != "0";
                if (motivo.Length == 0 && !decide) { if (Util.Bool(p, "mudou")) prontos.Add(new KeyValuePair<string, string>(rel, Util.Str(p, "hash"))); continue; }
                var d = new Dictionary<string, object> { { "arquivo", rel }, { "motivo", decide ? "Os dois lados mudaram os mesmos trechos." : motivo } };
                if (decide)
                    d["decisoes"] = Fazer(cfg, regras, rel).J.Decisoes.Select(x => new Dictionary<string, object> { { "linha", x.Linha }, { "destino", x.Destino },
                        { "base", x.Base }, { "origem", x.Origem }, { "sugestao", x.Sugestao }, { "repetido", x.Repetido }, { "parecidas", x.Parecidas }, { "soma", x.Soma } }).ToList();
                pendentes.Add(d);
            }
            var feitos = gravar ? Aplicar(cfg, pastaProjeto, prontos) : new List<Dictionary<string, object>>();
            foreach (var f in feitos.Where(x => x.ContainsKey("erro"))) pendentes.Add(new Dictionary<string, object> { { "arquivo", f["arquivo"] }, { "motivo", f["erro"] } });
            return new Dictionary<string, object>
            {
                { "gravados", feitos.Where(x => Util.Bool(x, "gravado")).Select(x => x["arquivo"]).ToList() },
                { "prontos", gravar ? new List<string>() : prontos.Select(x => x.Key).ToList() }, { "pendentes", pendentes },
                { "alertas", Adaptacoes.Resumo(cfg, pastaProjeto, inventario) }
            };
        }

        // ---------- conferencia final ----------
        const int MaxItens = 30; // exemplos por arquivo; o total vai em "total"

        /// <summary>
        /// Confere o destino: marcadores de conflito esquecidos, linhas que a origem criou e nao estao no destino, e regras de conversao que ainda
        /// se aplicam ao que veio da origem. So aponta; quem decide e o usuario.
        /// </summary>
        public static List<Dictionary<string, object>> Conferir(Dictionary<string, object> cfg, string pastaProjeto, IEnumerable<string> arquivos)
        {
            Perfil perfil = Perfil.Por(Perfil.Carregar(), Util.Str(cfg, "perfil"));
            List<RegraConv> todas = Conversor.Regras(perfil, pastaProjeto);
            var r = new List<Dictionary<string, object>>();
            foreach (string rel in arquivos)
            {
                Action<string, List<object>, int> achou = (tipo, itens, total) =>
                {
                    if (total > 0) r.Add(new Dictionary<string, object> { { "arquivo", rel }, { "tipo", tipo }, { "total", total }, { "itens", itens } });
                };
                Dictionary<string, object> a;
                try { a = Comparador.Abrir(cfg, rel, false); }
                catch { continue; } // binario ou inexistente: nao ha linhas para conferir
                string[][] v = Lados.Select(l => (string[])((Dictionary<string, object>)a[l])["linhas"]).ToArray();
                bool[] existe = Lados.Select(l => Util.Bool((Dictionary<string, object>)a[l], "existe")).ToArray();
                if (!existe[2]) continue;
                var itensM = new List<object>();
                int nM = 0;
                for (int i = 0; i < v[2].Length; i++)
                    if (Comparador.Marcador(new[] { v[2][i] }) == 0 && ++nM <= MaxItens) itensM.Add(Item(i, v[2][i], ""));
                achou("marcador", itensM, nM);
                bool form = Util.Str(a, "tipo") == "form";
                if (!existe[1] || form && Path.GetExtension(Util.Str((Dictionary<string, object>)a["origem"], "caminho")).ToLowerInvariant()
                    != Path.GetExtension(Util.Str((Dictionary<string, object>)a["destino"], "caminho")).ToLowerInvariant()) continue;

                List<RegraConv> regras = Conversor.RegrasDe(todas, perfil, rel);
                List<Conversor.Achado>[] mo, md;
                string[] kb = Conversor.Chaves(v[0], new List<RegraConv>(), out mo), kcru = Conversor.Chaves(v[1], new List<RegraConv>(), out mo), ko = Conversor.Chaves(v[1], regras, out mo),
                    kd = Conversor.Chaves(v[2], new List<RegraConv>(), out md), kcd = Conversor.Chaves(v[2], regras, out md);
                var naBase = new HashSet<string>(kb);
                var noDestino = new HashSet<string>(kd);
                noDestino.UnionWith(kcd);
                var novas = new HashSet<string>();
                int[] bo = Diff.Correspondencia(kb, kcru);
                var faltam = new List<object>();
                int nF = 0;
                for (int i = 0; i < ko.Length; i++)
                {
                    // So conta linha com conteudo proprio: "end;", "begin" e afins nao dizem nada.
                    if (bo[i] >= 0 || naBase.Contains(kcru[i]) || ko[i].Count(char.IsLetterOrDigit) < 6) continue;
                    novas.Add(ko[i]);
                    novas.Add(kcru[i]);
                    if (!noDestino.Contains(ko[i]) && !noDestino.Contains(kcru[i]) && ++nF <= MaxItens) faltam.Add(Item(i, v[1][i], ""));
                }
                achou("ausente", faltam, nF);
                var avisos = new List<object>();
                int nA = 0;
                for (int i = 0; i < kd.Length; i++)
                    if (novas.Contains(kd[i]))
                        foreach (Conversor.Achado m in md[i]) if (++nA <= MaxItens) avisos.Add(Item(i, v[2][i], m.Nome + (m.Motivo.Length > 0 ? ": " + m.Motivo : "")));
                achou("aviso", avisos, nA);
            }
            return r;
        }

        static Dictionary<string, object> Item(int linha, string texto, string nota)
        {
            return new Dictionary<string, object> { { "linha", linha + 1 }, { "texto", texto.Trim().Length > 200 ? texto.Trim().Substring(0, 200) + "..." : texto.Trim() }, { "nota", nota } };
        }

        // ---------- concluir ----------
        /// <summary>
        /// A base do projeto passa a ser a versao da origem: o que foi levado deixa de ser diferenca. Exige o ultimo inventario sem pendencias e as
        /// pastas sem mudanca depois dele. Nao toca nos fontes.
        /// </summary>
        public static Dictionary<string, object> Concluir(string pastaProjeto)
        {
            string arq = Path.Combine(pastaProjeto, "projeto.json");
            var pj = Util.LerJsonArquivo(arq);
            var hist = Util.LerCsv(Path.Combine(pastaProjeto, "historico.csv"));
            string rel = hist.Count > 0 && hist[hist.Count - 1].ContainsKey("Relatorio") ? hist[hist.Count - 1]["Relatorio"] : "";
            if (rel.Length == 0 || !File.Exists(Relatorio.ArqCsv(pastaProjeto, rel))) throw new Exception("Gere o inventário antes de concluir o merge.");
            string csv = Relatorio.ArqCsv(pastaProjeto, rel);
            var linhas = Util.LerCsv(csv);
            int pend = linhas.Count(x => Motor.ExigeAcao(x["Classe"]));
            if (pend > 0) throw new Exception("Ainda há " + pend + " arquivo(s) que exigem ação no último inventário.");
            string[] pastas = Lados.Select(k => Util.Restaurar(Util.Str(pj, k), Util.Str(pj, k + "Rel"))).ToArray();
            var ent = Util.Obj(Relatorio.Meta(pastaProjeto, rel), "entradas");
            for (int i = 0; i < 3; i++)
                if (!Directory.Exists(pastas[i]) || !pastas[i].TrimEnd('\\').Equals(Util.Str(ent, Lados[i]).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    throw new Exception("As pastas do projeto não são mais as do último inventário. Gere um novo antes de concluir.");
            DateTime quando = File.GetLastWriteTime(csv);
            Perfil perfil = Perfil.Por(Perfil.Carregar(), Util.Str(pj, "perfil"));
            Func<string, bool> gerado = f => { string t = perfil.Tipo(Path.GetExtension(f)); return t == "build" || t == "lixo"; }; // compilar para testar nao conta
            for (int i = 1; i < 3; i++)
                if (Directory.EnumerateFiles(pastas[i], "*", SearchOption.AllDirectories)
                    .Any(f => (File.GetLastWriteTime(f) > quando || File.GetCreationTime(f) > quando) && !gerado(f)))
                    throw new Exception("Há arquivos alterados depois do último inventário. Atualize o inventário antes de concluir.");

            string reg = Path.Combine(pastaProjeto, "merges.json");
            var merges = Util.ListaObj(Util.LerJsonArquivo(reg), "merges");
            merges.Add(new Dictionary<string, object> { { "data", DateTime.Now.ToString("yyyy-MM-dd HH:mm") }, { "base", pastas[0] }, { "origem", pastas[1] }, { "destino", pastas[2] },
                { "relatorio", rel } });
            Util.GravarJson(reg, new Dictionary<string, object> { { "merges", merges } });
            pj["base"] = pastas[1];
            pj["baseRel"] = Util.Relativo(pastas[1]);
            Util.GravarJson(arq, pj);
            Resolvidos.Arquivar(pastaProjeto);
            // Renomeados: a base agora e a origem, entao o nome na base passa a ser o da origem.
            List<Associado> assoc = Associado.Ler(pastaProjeto);
            foreach (Associado x in assoc) x.Rel[0] = x.Rel[1];
            if (assoc.Count > 0) Associado.Gravar(pastaProjeto, assoc.Where(x => x.Rel.Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1).ToList());
            return new Dictionary<string, object> { { "ok", true }, { "base", pastas[1] } };
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
