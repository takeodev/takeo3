// Take3 - perfis de linguagem (app\perfis\<id>\perfil.json) e identificacao automatica das pastas.
// Criado por Takeo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    internal sealed class Regra
    {
        public string Id, Nome, Padrao, Descricao;
        public bool Ativa;
    }

    internal sealed class Geracao
    {
        public string Rotulo, Nome;
        public List<string> Indicadores = new List<string>();
    }

    /// <summary>
    /// Regras de uma linguagem: quais extensoes sao texto, tela, gerado na compilacao etc.
    /// Para outra linguagem, basta criar uma nova pasta em app\perfis com um perfil.json (sem recompilar).
    /// </summary>
    internal sealed class Perfil
    {
        public string Id, Nome, Pasta, PrefixoLixo, GuiaArquivo;
        public int Prioridade;
        public List<string> Indicadores, PastasFonte, ExtTexto, ExtCodigo, ExtBuild, ExtTela, PastasIgnoradas, Excluir, ArquivosProjeto, PastasCompilacao, ExtCompilacao, ExtLocais;
        public List<Geracao> Geracoes = new List<Geracao>();
        public List<Regra> Regras = new List<Regra>();
        public bool TextoPorPadrao;

        public static List<Perfil> Carregar()
        {
            var r = new List<Perfil>();
            if (!Directory.Exists(App.PastaPerfis)) return r;
            foreach (string dir in Directory.GetDirectories(App.PastaPerfis))
            {
                string arq = Path.Combine(dir, "perfil.json");
                if (!File.Exists(arq)) continue;
                var d = Util.LerJsonArquivo(arq);
                var p = new Perfil
                {
                    Id = Util.Str(d, "id"), Nome = Util.Str(d, "nome"), Pasta = dir,
                    PrefixoLixo = Util.Str(d, "prefixoLixo"),
                    GuiaArquivo = Util.Str(d, "guiaMigracao"),
                    Prioridade = Util.Int(Util.Str(d, "prioridade")),
                    TextoPorPadrao = Util.Bool(d, "textoPorPadrao"),
                    Indicadores = Util.Lista(d, "indicadores"),
                    PastasFonte = Util.Lista(d, "pastasFonte"),
                    ExtTexto = Minusculas(Util.Lista(d, "extensoesTexto")),
                    ExtCodigo = Minusculas(Util.Lista(d, "extensoesCodigo")),
                    ExtBuild = Minusculas(Util.Lista(d, "extensoesGeradas")),
                    ExtTela = Minusculas(Util.Lista(d, "extensoesTela")),
                    PastasIgnoradas = Util.Lista(d, "pastasIgnoradas"),
                    Excluir = Util.Lista(d, "excluirPadrao"),
                    ArquivosProjeto = Util.Lista(d, "arquivosProjeto"),
                    PastasCompilacao = Util.Lista(d, "pastasCompilacao"),
                    ExtCompilacao = Minusculas(Util.Lista(d, "extensoesCompilacao")),
                    ExtLocais = Minusculas(Util.Lista(d, "extensoesLocais"))
                };
                if (p.Id.Length == 0) p.Id = Path.GetFileName(dir);
                if (p.Nome.Length == 0) p.Nome = p.Id;
                foreach (var g in Util.ListaObj(d, "geracoes"))
                    p.Geracoes.Add(new Geracao { Rotulo = Util.Str(g, "rotulo"), Nome = Util.Str(g, "nome"), Indicadores = Util.Lista(g, "indicadores") });
                foreach (var g in Util.ListaObj(d, "regrasExclusao"))
                    p.Regras.Add(new Regra { Id = Util.Str(g, "id"), Nome = Util.Str(g, "nome"), Padrao = Util.Str(g, "padrao"),
                        Descricao = Util.Str(g, "descricao"), Ativa = Util.Bool(g, "ativa") });
                r.Add(p);
            }
            return r.OrderByDescending(x => x.Prioridade).ToList();
        }

        static List<string> Minusculas(List<string> l) { return l.Select(x => x.ToLowerInvariant()).ToList(); }

        public static Perfil Por(List<Perfil> perfis, string id)
        {
            return perfis.FirstOrDefault(p => p.Id.Equals(id ?? "", StringComparison.OrdinalIgnoreCase))
                ?? perfis.FirstOrDefault(p => p.Id == "generico") ?? perfis.FirstOrDefault();
        }

        /// <summary>texto, form (tela), build (gerado), lixo (copia automatica) ou binario.</summary>
        public string Tipo(string ext)
        {
            string e = ext.ToLowerInvariant();
            if (PrefixoLixo.Length > 0 && e.StartsWith(PrefixoLixo)) return "lixo";
            if (ExtBuild.Contains(e)) return "build";
            if (ExtTela.Contains(e)) return "form";
            if (ExtTexto.Contains(e)) return "texto";
            return TextoPorPadrao && e.Length > 0 ? "texto?" : "binario";
        }

        public string GuiaCaminho()
        {
            if (string.IsNullOrEmpty(GuiaArquivo)) return "";
            string p = Path.Combine(Pasta, GuiaArquivo);
            return File.Exists(p) ? p : "";
        }
    }

    /// <summary>O que o Take3 descobriu sobre uma pasta escolhida.</summary>
    internal sealed class InfoPasta
    {
        public string Escolhida, Fontes, Versao, Produto, Erro = "";
        public Perfil Perfil;
        public Geracao Geracao;
        public int Arquivos;
        public List<string> Projetos = new List<string>();

        public Dictionary<string, object> ParaJson()
        {
            return new Dictionary<string, object>
            {
                { "ok", Erro.Length == 0 }, { "erro", Erro }, { "fontes", Fontes ?? "" }, { "versao", Versao ?? "" },
                { "produto", Produto ?? "" }, { "perfil", Perfil == null ? "" : Perfil.Nome },
                { "geracao", Geracao == null ? "" : Geracao.Nome }, { "rotulo", Geracao == null ? "" : Geracao.Rotulo },
                { "arquivos", Arquivos }, { "projetos", Projetos.Take(6).ToList() }
            };
        }
    }

    internal static class Identificador
    {
        static readonly string[] Genericas = { "fontes", "fonte", "src", "source", "sources", "codigo", "código" };

        public static InfoPasta Pasta(string caminho, List<Perfil> perfis)
        {
            var info = new InfoPasta { Escolhida = caminho ?? "" };
            try
            {
                if (string.IsNullOrWhiteSpace(caminho)) { info.Erro = "Pasta não informada."; return info; }
                string full = Path.GetFullPath(caminho.Trim().Trim('"'));
                if (!Directory.Exists(full)) { info.Erro = "Pasta não encontrada."; return info; }
                // Se a pasta tem uma subpasta "fontes" (ou equivalente do perfil), compara a partir dela.
                var nomesFonte = perfis.SelectMany(p => p.PastasFonte).Concat(new[] { "fontes" }).Distinct(StringComparer.OrdinalIgnoreCase);
                foreach (string n in nomesFonte)
                {
                    string sub = Path.Combine(full, n);
                    if (Directory.Exists(sub)) { full = sub; break; }
                }
                info.Fontes = full.TrimEnd('\\');
                string pastaVersao = info.Fontes;
                if (Genericas.Contains(Path.GetFileName(pastaVersao), StringComparer.OrdinalIgnoreCase))
                    pastaVersao = Path.GetDirectoryName(pastaVersao) ?? pastaVersao;
                info.Versao = Path.GetFileName(pastaVersao);
                string pai = Path.GetDirectoryName(pastaVersao);
                info.Produto = pai == null ? "" : Path.GetFileName(pai);

                var nomes = new List<string>();
                foreach (string f in Directory.EnumerateFiles(info.Fontes, "*", SearchOption.AllDirectories)) nomes.Add(Path.GetFileName(f));
                info.Arquivos = nomes.Count;

                // Perfil: o que tiver mais arquivos indicadores.
                int melhor = 0;
                foreach (Perfil p in perfis)
                {
                    if (p.Indicadores.Count == 0) continue;
                    var res = p.Indicadores.Select(Util.Curinga).ToList();
                    int n = nomes.Count(x => res.Any(r => r.IsMatch(x)));
                    if (n > melhor) { melhor = n; info.Perfil = p; }
                }
                if (info.Perfil == null) info.Perfil = Perfil.Por(perfis, "generico");
                if (info.Perfil != null)
                {
                    // Geracao: soma de pontos dos indicadores ("*.fmx:10" = cada arquivo .fmx vale 10). Vence a maior soma.
                    int pontos = 0;
                    foreach (Geracao g in info.Perfil.Geracoes)
                    {
                        int soma = 0;
                        foreach (string ind in g.Indicadores)
                        {
                            int dp = ind.LastIndexOf(':');
                            int peso = dp > 0 ? Math.Max(1, Util.Int(ind.Substring(dp + 1))) : 1;
                            Regex re = Util.Curinga(dp > 0 ? ind.Substring(0, dp) : ind);
                            soma += nomes.Count(x => re.IsMatch(x)) * peso;
                        }
                        if (soma > pontos) { pontos = soma; info.Geracao = g; }
                    }
                    var proj = info.Perfil.ArquivosProjeto.Select(Util.Curinga).ToList();
                    info.Projetos = nomes.Where(x => proj.Any(r => r.IsMatch(x)))
                        .GroupBy(x => Path.GetFileNameWithoutExtension(x), StringComparer.OrdinalIgnoreCase)
                        .OrderByDescending(g => g.Count()).Select(g => g.Key).ToList();
                }
            }
            catch (Exception ex) { info.Erro = ex.Message; }
            return info;
        }

        /// <summary>Sugere projeto, rotulos e modo a partir das tres pastas.</summary>
        public static Dictionary<string, object> Identificar(string pBase, string pOrigem, string pDestino, List<string> excluir)
        {
            var perfis = Perfil.Carregar();
            InfoPasta b = Pasta(pBase, perfis), o = Pasta(pOrigem, perfis), d = Pasta(pDestino, perfis);
            var validas = new[] { b, o, d }.Where(x => x.Erro.Length == 0).ToList();

            string projeto = "";
            var produtos = validas.Where(x => !string.IsNullOrEmpty(x.Produto)).GroupBy(x => x.Produto, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Count()).ToList();
            if (produtos.Count > 0 && (produtos[0].Count() >= 2 || validas.Count == 1)) projeto = produtos[0].First().Produto;
            if (projeto.Length == 0)
            {
                var fonteNome = o.Erro.Length == 0 ? o : validas.FirstOrDefault();
                if (fonteNome != null) projeto = fonteNome.Projetos.Count > 0 ? fonteNome.Projetos[0] : fonteNome.Versao;
            }

            Perfil perfil = validas.Select(x => x.Perfil).Where(x => x != null).GroupBy(x => x.Id)
                .OrderByDescending(g => g.Count()).Select(g => g.First()).FirstOrDefault() ?? Perfil.Por(perfis, "generico");
            string rotO = "", rotD = "", nomeO = "", nomeD = "";
            if (o.Geracao != null) { rotO = o.Geracao.Rotulo; nomeO = o.Geracao.Nome; }
            if (d.Geracao != null) { rotD = d.Geracao.Rotulo; nomeD = d.Geracao.Nome; }
            string modo = "versoes", titulo;
            if (rotO.Length > 0 && rotD.Length > 0 && rotO != rotD)
            {
                modo = "migracao";
                titulo = nomeO + " → " + nomeD;
            }
            else
            {
                rotO = "Origem"; rotD = "Destino";
                titulo = "Comparação de versões";
            }
            string pastaProj = Util.NomeSeguro(projeto);
            return new Dictionary<string, object>
            {
                { "base", b.ParaJson() }, { "origem", o.ParaJson() }, { "destino", d.ParaJson() },
                { "projeto", projeto }, { "projetoExiste", projeto.Length > 0 && Directory.Exists(Path.Combine(App.PastaProjetos, pastaProj)) },
                { "perfil", perfil == null ? "" : perfil.Id }, { "perfilNome", perfil == null ? "" : perfil.Nome },
                { "excluir", perfil == null ? new List<string>() : perfil.Regras.Where(x => x.Ativa).Select(x => x.Padrao).ToList() },
                { "regras", perfis.ToDictionary(p => p.Id, p => (object)p.Regras.Select(x => new Dictionary<string, object> { { "id", x.Id }, { "nome", x.Nome }, { "padrao", x.Padrao }, { "descricao", x.Descricao }, { "ativa", x.Ativa } }).ToList()) },
                { "rotuloOrigem", rotO }, { "rotuloDestino", rotD }, { "modo", modo }, { "titulo", titulo },
                { "perfis", perfis.Select(p => new Dictionary<string, object> { { "id", p.Id }, { "nome", p.Nome } }).ToList() },
                { "estrutura", Estrutura(b, o, d, perfil, excluir) }
            };
        }

        /// <summary>
        /// Confere, antes de gerar, se as versoes tem os mesmos arquivos de codigo (mesmo nome e pasta). O inventario casa os arquivos
        /// pelo caminho: se o destino ou a origem foi reorganizado (arquivos renomeados, divididos ou movidos), quase tudo aparece como
        /// removido ou novo, e o painel avisa antes.
        /// </summary>
        static Dictionary<string, object> Estrutura(InfoPasta b, InfoPasta o, InfoPasta d, Perfil perfil, List<string> excluir)
        {
            if (perfil == null || b.Erro.Length > 0 || o.Erro.Length > 0 || d.Erro.Length > 0) return null;
            try
            {
                // Sem configuracao salva, valem as regras de exclusao que ja vem marcadas no perfil.
                var fora = (excluir ?? perfil.Regras.Where(x => x.Ativa).Select(x => x.Padrao)).Where(x => x.Trim().Length > 0)
                    .Select(x => Util.Curinga(x.Trim())).ToList();
                var kb = Codigo(b.Fontes, perfil, fora);
                if (kb.Count == 0) return null;
                var r = new Dictionary<string, object> { { "base", kb.Count } };
                // Exemplos: primeiro as telas e a extensao mais comum (as units, no Delphi), depois os demais arquivos.
                string principal = kb.Values.Select(x => Path.GetExtension(x).ToLowerInvariant()).GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key;
                Func<string, int> peso = x => x.EndsWith(" (tela)") || Path.GetExtension(x).ToLowerInvariant() == principal ? 0 : 1;
                foreach (var lado in new[] { new { Nome = "origem", Info = o }, new { Nome = "destino", Info = d } })
                {
                    var k = Codigo(lado.Info.Fontes, perfil, fora);
                    int comum = kb.Keys.Count(k.ContainsKey);
                    var nomes = new HashSet<string>(k.Keys.Select(x => x.Substring(x.LastIndexOf('\\') + 1)));
                    int movidos = kb.Keys.Count(x => !k.ContainsKey(x) && nomes.Contains(x.Substring(x.LastIndexOf('\\') + 1)));
                    int pct = (int)Math.Round(100.0 * comum / kb.Count);
                    r[lado.Nome] = new Dictionary<string, object>
                    {
                        { "total", k.Count }, { "comum", comum }, { "pct", pct }, { "movidos", movidos },
                        { "nivel", pct < 50 ? "alto" : pct < 75 ? "medio" : "" },
                        { "soBase", kb.Where(x => !k.ContainsKey(x.Key)).Select(x => x.Value).OrderBy(peso).ThenBy(x => x, StringComparer.OrdinalIgnoreCase).Take(8).ToList() },
                        { "soLado", k.Where(x => !kb.ContainsKey(x.Key)).Select(x => x.Value).OrderBy(peso).ThenBy(x => x, StringComparer.OrdinalIgnoreCase).Take(8).ToList() },
                        { "qtSoBase", kb.Count - comum }, { "qtSoLado", k.Count - comum }
                    };
                }
                return r;
            }
            catch { return null; }
        }

        /// <summary>Arquivos de codigo e telas da pasta (chave sem maiusculas; tela agrupada pelo nome, como no inventario).</summary>
        static Dictionary<string, string> Codigo(string raiz, Perfil perfil, List<Regex> fora)
        {
            var r = new Dictionary<string, string>(StringComparer.Ordinal);
            var ign = perfil.PastasIgnoradas.Select(x => "\\" + x.ToLowerInvariant() + "\\").ToList();
            foreach (string f in Directory.EnumerateFiles(raiz, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(raiz.Length).TrimStart('\\');
                string low = "\\" + rel.ToLowerInvariant();
                if (ign.Any(low.Contains) || fora.Any(x => x.IsMatch(rel))) continue;
                string ext = Path.GetExtension(f);
                string tipo = perfil.Tipo(ext);
                if (tipo != "texto" && tipo != "form") continue;
                // Configuracao do projeto (.cfg, .dof...) muda de uma geracao para outra e nao indica reorganizacao do codigo.
                if (tipo == "texto" && perfil.ExtCodigo.Count > 0 && !perfil.ExtCodigo.Contains(ext.ToLowerInvariant())) continue;
                string chave = tipo == "form" ? rel.Substring(0, rel.Length - ext.Length).ToLowerInvariant() + "._form_" : rel.ToLowerInvariant();
                r[chave] = tipo == "form" ? rel.Substring(0, rel.Length - ext.Length) + " (tela)" : rel;
            }
            return r;
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
