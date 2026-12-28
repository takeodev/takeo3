// Take3 - servidor web interno (somente nesta maquina, 127.0.0.1) que atende o painel e os relatorios.
// Criado por Takeo.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    internal sealed class Servidor
    {
        TcpListener ouvinte;
        Thread laco;
        volatile bool ativo;
        public int Porta;
        readonly Progresso progresso = new Progresso();
        readonly object trava = new object();

        public int Iniciar(int preferida)
        {
            for (int p = preferida; p < preferida + 40; p++)
            {
                try { ouvinte = new TcpListener(IPAddress.Loopback, p); ouvinte.Start(); Porta = p; break; }
                catch (SocketException) { ouvinte = null; }
            }
            if (ouvinte == null) { ouvinte = new TcpListener(IPAddress.Loopback, 0); ouvinte.Start(); Porta = ((IPEndPoint)ouvinte.LocalEndpoint).Port; }
            ativo = true;
            laco = new Thread(Aceitar) { IsBackground = true, Name = "Take3-http" };
            laco.Start();
            return Porta;
        }

        public void Parar()
        {
            ativo = false;
            try { ouvinte.Stop(); } catch { }
        }

        void Aceitar()
        {
            while (ativo)
            {
                TcpClient c;
                try { c = ouvinte.AcceptTcpClient(); }
                catch { if (!ativo) return; continue; }
                ThreadPool.QueueUserWorkItem(delegate { Atender(c); });
            }
        }

        // ---------- HTTP minimo ----------
        sealed class Pedido
        {
            public string Metodo, Caminho, Consulta = "";
            public Dictionary<string, string> Cab = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public byte[] Corpo = new byte[0];
            public Dictionary<string, object> Json() { return Util.LerJson(Encoding.UTF8.GetString(Corpo)); }
            public string Param(string nome)
            {
                foreach (string par in Consulta.Split('&'))
                {
                    int i = par.IndexOf('=');
                    if (i > 0 && Uri.UnescapeDataString(par.Substring(0, i)) == nome) return Uri.UnescapeDataString(par.Substring(i + 1).Replace('+', ' '));
                }
                return "";
            }
        }

        void Atender(TcpClient c)
        {
            try
            {
                using (c)
                using (NetworkStream s = c.GetStream())
                {
                    s.ReadTimeout = 15000;
                    Pedido p = Ler(s);
                    if (p == null) return;
                    int st;
                    string tipo;
                    byte[] corpo;
                    string extra = "";
                    try { Rotear(p, out st, out tipo, out corpo, ref extra); }
                    catch (Exception ex) { st = 500; tipo = "application/json"; corpo = Util.Utf8.GetBytes(Util.Json(new Dictionary<string, object> { { "erro", ex.Message } })); }
                    string cab = "HTTP/1.1 " + st + " " + (st == 200 ? "OK" : st == 404 ? "Not Found" : st == 403 ? "Forbidden" : "Error") + "\r\n" +
                                 "Content-Type: " + tipo + "\r\nContent-Length: " + corpo.Length + "\r\nCache-Control: no-store\r\n" +
                                 "X-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\n" + extra + "Connection: close\r\n\r\n";
                    byte[] b = Encoding.ASCII.GetBytes(cab);
                    s.Write(b, 0, b.Length);
                    if (p.Metodo != "HEAD") s.Write(corpo, 0, corpo.Length);
                    s.Flush();
                }
            }
            catch { }
        }

        static Pedido Ler(NetworkStream s)
        {
            var buf = new MemoryStream();
            var tmp = new byte[8192];
            int fim = -1;
            while (fim < 0)
            {
                int n = s.Read(tmp, 0, tmp.Length);
                if (n <= 0) return null;
                buf.Write(tmp, 0, n);
                if (buf.Length > 65536) return null;
                fim = Indice(buf.GetBuffer(), (int)buf.Length);
            }
            byte[] todos = buf.ToArray();
            string cab = Encoding.UTF8.GetString(todos, 0, fim);
            string[] ls = cab.Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] pri = ls[0].Split(' ');
            if (pri.Length < 2) return null;
            var p = new Pedido { Metodo = pri[0].ToUpperInvariant() };
            string alvo = pri[1];
            int q = alvo.IndexOf('?');
            if (q >= 0) { p.Consulta = alvo.Substring(q + 1); alvo = alvo.Substring(0, q); }
            p.Caminho = Uri.UnescapeDataString(alvo);
            for (int i = 1; i < ls.Length; i++)
            {
                int d = ls[i].IndexOf(':');
                if (d > 0) p.Cab[ls[i].Substring(0, d).Trim()] = ls[i].Substring(d + 1).Trim();
            }
            string cl;
            int tam = p.Cab.TryGetValue("Content-Length", out cl) ? Util.Int(cl) : 0;
            if (tam > 24 * 1024 * 1024) return null;
            var corpo = new MemoryStream();
            corpo.Write(todos, fim + 4, todos.Length - fim - 4);
            while (corpo.Length < tam)
            {
                int n = s.Read(tmp, 0, tmp.Length);
                if (n <= 0) break;
                corpo.Write(tmp, 0, n);
            }
            p.Corpo = corpo.ToArray();
            return p;
        }

        static int Indice(byte[] b, int n)
        {
            for (int i = 0; i + 3 < n; i++) if (b[i] == 13 && b[i + 1] == 10 && b[i + 2] == 13 && b[i + 3] == 10) return i;
            return -1;
        }

        static byte[] J(object o) { return Util.Utf8.GetBytes(Util.Json(o)); }

        void Rotear(Pedido p, out int st, out string tipo, out byte[] corpo, ref string extra)
        {
            st = 200;
            tipo = "application/json; charset=utf-8";
            // Protecao: so aceita pedidos enderecados a esta maquina (evita acesso por outro site via DNS).
            string host;
            p.Cab.TryGetValue("Host", out host);
            host = (host ?? "").ToLowerInvariant();
            if (host != "127.0.0.1:" + Porta && host != "localhost:" + Porta) { st = 403; corpo = J("host"); return; }

            if (p.Caminho.StartsWith("/api/"))
            {
                // Fora as rotas so de leitura, exige POST e o cabecalho proprio do painel (um site externo nao consegue envia-lo).
                string marca;
                if (Array.IndexOf(RotasLeitura, p.Caminho.Substring(5)) < 0 && (p.Metodo != "POST" || !p.Cab.TryGetValue("X-Take3", out marca) || marca != "1")) { st = 403; corpo = J("origem"); return; }
                corpo = J(Api(p));
                return;
            }
            if (p.Caminho.StartsWith("/r/"))
            {
                string[] partes = p.Caminho.Substring(3).Split('/');
                string arq = partes.Length == 2 ? Path.Combine(App.PastaProjetos, partes[0], "resultados", partes[1]) : "";
                // Relatorio montado na hora (CSV + dados da execucao), sempre com o modelo atual. "?baixar=1" exporta o HTML unico.
                if (partes.Length == 2 && !partes[0].Contains("..") && Relatorio.NomeValido(partes[1]) && Dentro(arq, App.PastaProjetos))
                {
                    string montado = Relatorio.Montar(Path.Combine(App.PastaProjetos, partes[0]), partes[1]);
                    if (montado != null)
                    {
                        tipo = "text/html; charset=utf-8";
                        extra = "Cache-Control: no-store\r\n";
                        if (p.Param("baixar") == "1")
                            extra += "Content-Disposition: attachment; filename=\"" + Util.NomeSeguro(partes[0]) + " - " + partes[1] + "\"\r\n";
                        corpo = Util.Utf8.GetBytes(montado);
                        // HTML gravado por versoes antigas: nao e mais usado (o CSV tem os dados e o relatorio e montado na hora).
                        try { if (File.Exists(arq)) File.Delete(arq); } catch { }
                        return;
                    }
                }
                // So arquivos da pasta resultados do proprio projeto (nunca "..\projeto.json" e afins).
                if (partes.Length != 2 || partes[0].Contains("..") || partes[1].IndexOfAny(new[] { '\\', ':' }) >= 0 || partes[1].Contains("..") ||
                    !Dentro(arq, Path.Combine(App.PastaProjetos, partes[0], "resultados")) || !File.Exists(arq))
                { st = 404; tipo = "text/plain; charset=utf-8"; corpo = Util.Utf8.GetBytes("Relatório não encontrado."); return; }
                tipo = Mime(arq);
                if (arq.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) extra = "Content-Disposition: attachment; filename=\"" + Path.GetFileName(arq) + "\"\r\n";
                corpo = File.ReadAllBytes(arq);
                return;
            }
            string rel = p.Caminho == "/" ? "index.html" : p.Caminho == "/favicon.ico" ? "assets/take3.ico" : p.Caminho.TrimStart('/');
            string f = Path.Combine(App.PastaWeb, rel.Replace('/', '\\'));
            if (!Dentro(f, App.PastaWeb) || !File.Exists(f) || rel.Equals("relatorio_modelo.html", StringComparison.OrdinalIgnoreCase))
            { st = 404; tipo = "text/plain; charset=utf-8"; corpo = Util.Utf8.GetBytes("Não encontrado."); return; }
            tipo = Mime(f);
            corpo = File.ReadAllBytes(f);
        }

        static bool Dentro(string arq, string raiz)
        {
            if (string.IsNullOrEmpty(arq)) return false;
            try { return Path.GetFullPath(arq).StartsWith(Path.GetFullPath(raiz).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        static string Mime(string f)
        {
            switch (Path.GetExtension(f).ToLowerInvariant())
            {
                case ".html": return "text/html; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".js": return "text/javascript; charset=utf-8";
                case ".png": return "image/png";
                case ".jpg": return "image/jpeg";
                case ".svg": return "image/svg+xml";
                case ".ico": return "image/x-icon";
                case ".csv": return "text/csv; charset=utf-8";
                case ".json": return "application/json; charset=utf-8";
                default: return "application/octet-stream";
            }
        }

        // ---------- API do painel ----------
        /// <summary>Unicas rotas aceitas por GET: nao gravam nem mudam nada.</summary>
        static readonly string[] RotasLeitura = { "estado", "progresso", "historico" };

        object Api(Pedido p)
        {
            string rota = p.Caminho.Substring(5);
            switch (rota)
            {
                case "estado": return Estado();
                case "pasta": return EscolherPasta(p.Json());
                case "identificar": return Identificar(p.Json());
                case "executar": return Executar(p.Json());
                case "progresso": return progresso.ParaJson();
                case "preferencia": return Preferencia(p.Json());
                case "historico": return Historico(p.Param("projeto"));
                case "execucao-excluir": return ExcluirExecucao(p.Json());
                case "abrir-pasta": return AbrirPasta(p.Json());
                case "reprocessar": return Reprocessar(p.Json());
                case "refazer-info": return RefazerInfo(p.Json());
                case "refazer": return Refazer(p.Json());
                case "refazer-todos": return RefazerTodos(p.Json());
                case "comparar":
                    {
                        var q = p.Json();
                        var cfg = ConfigProjeto(Util.Str(q, "projeto"));
                        var r = Comparador.Abrir(cfg, Util.Str(q, "arquivo"));
                        r["projeto"] = Util.Str(cfg, "nome");
                        r["rotO"] = Padrao(Util.Str(cfg, "rotuloOrigem"), "Origem");
                        r["rotD"] = Padrao(Util.Str(cfg, "rotuloDestino"), "Destino");
                        string[] cam = Comparador.Caminhos(cfg, Util.Str(q, "arquivo"));
                        r["resolvido"] = Resolvidos.Vale(Resolvidos.Ler(Util.Str(cfg, "_pasta")), Util.Str(q, "arquivo"), cam[1], cam[2]);
                        r["travaOrigem"] = Util.Bool(cfg, "travarOrigem");
                        r["converte"] = Util.Str(r, "tipo") != "form" && Conversor.Tem(Perfil.Por(Perfil.Carregar(), Util.Str(cfg, "perfil")),
                            Path.Combine(App.PastaProjetos, Util.NomeSeguro(Util.Str(q, "projeto"))));
                        return r;
                    }
                case "comparar-diff":
                    {
                        var q = p.Json();
                        return Comparador.Calcular(Util.Lista(q, "base").ToArray(), Util.Lista(q, "origem").ToArray(), Util.Lista(q, "destino").ToArray());
                    }
                case "comparar-levar":
                    {
                        var q = p.Json();
                        string nome = Util.Str(q, "projeto");
                        var cfg = ConfigProjeto(nome);
                        return Conversor.Levar(Perfil.Por(Perfil.Carregar(), Util.Str(cfg, "perfil")), Path.Combine(App.PastaProjetos, Util.NomeSeguro(nome)),
                            Util.Str(q, "arquivo"), Padrao(Util.Str(cfg, "rotuloOrigem"), "Origem"), Padrao(Util.Str(cfg, "rotuloDestino"), "Destino"),
                            Util.Lista(q, "base").ToArray(), Util.Lista(q, "origem").ToArray(), Util.Lista(q, "destino").ToArray(),
                            Util.Int(Util.Str(q, "i0")), Util.Int(Util.Str(q, "i1")), Util.Int(Util.Str(q, "j0")), Util.Int(Util.Str(q, "j1")));
                    }
                case "merge-previa":
                    {
                        var q = p.Json();
                        SoUltimo(q);
                        string nome = Util.Str(q, "projeto");
                        return new Dictionary<string, object> { { "arquivos", Merge.Previa(ConfigProjeto(nome),
                            Path.Combine(App.PastaProjetos, Util.NomeSeguro(nome)), Util.Lista(q, "arquivos")) } };
                    }
                case "merge-conferir":
                    {
                        var q = p.Json();
                        SoUltimo(q);
                        string nome = Util.Str(q, "projeto");
                        var cfg = ConfigProjeto(nome);
                        string pasta = Util.Str(cfg, "_pasta"), ult = UltimoRelatorio(pasta);
                        return new Dictionary<string, object> { { "itens", Merge.Conferir(cfg, pasta, Util.Lista(q, "arquivos")) },
                            { "alertas", ult.Length == 0 ? 0 : Adaptacoes.Resumo(cfg, pasta, Util.LerCsv(Relatorio.ArqCsv(pasta, ult))).Count } };
                    }
                case "merge-concluir":
                    lock (trava)
                    {
                        if (progresso.Rodando) throw new Exception("Aguarde: há um inventário em andamento.");
                        SoUltimo(p.Json());
                        return Merge.Concluir(PastaDoProjeto(Util.NomeSeguro(Util.Str(p.Json(), "projeto").Trim())));
                    }
                case "resolver":
                    {
                        var q = p.Json();
                        SoUltimo(q);
                        string nome = Util.Str(q, "projeto");
                        lock (trava) Resolvidos.Marcar(ConfigProjeto(nome), Path.Combine(App.PastaProjetos, Util.NomeSeguro(nome)), Util.Lista(q, "arquivos"), Util.Bool(q, "resolvido"));
                        return new Dictionary<string, object> { { "ok", true } };
                    }
                case "renomeados":
                    {
                        SoUltimo(p.Json());
                        var cfg = ConfigProjeto(Util.Str(p.Json(), "projeto"));
                        string pasta = Util.Str(cfg, "_pasta"), ult = UltimoRelatorio(pasta);
                        if (ult.Length == 0) throw new Exception("Gere o inventário antes de associar arquivos.");
                        return Associado.Sugerir(cfg, pasta, Util.LerCsv(Relatorio.ArqCsv(pasta, ult)));
                    }
                case "renomeados-gravar":
                    {
                        var q = p.Json();
                        SoUltimo(q);
                        var cfg = ConfigProjeto(Util.Str(q, "projeto"));
                        lock (trava) Associado.Trocar(cfg, Util.Str(cfg, "_pasta"), Util.ListaObj(q, "itens"));
                        return new Dictionary<string, object> { { "ok", true } };
                    }
                case "adaptacoes":
                    {
                        var q = p.Json();
                        var cfg = ConfigProjeto(Util.Str(q, "projeto"));
                        string pasta = Util.Str(cfg, "_pasta");
                        List<string> l = Util.Lista(q, "arquivos");
                        if (l.Count == 0)
                        {
                            string ult = UltimoRelatorio(pasta);
                            if (ult.Length == 0) throw new Exception("Gere o inventário antes de conferir as adaptações.");
                            l = Adaptacoes.Alvos(Util.LerCsv(Relatorio.ArqCsv(pasta, ult))).ToList();
                        }
                        return new Dictionary<string, object> { { "projeto", Util.Str(cfg, "nome") }, { "destino", Util.Str(cfg, "rotuloDestino") },
                            { "arquivos", Adaptacoes.Listar(cfg, pasta, l, Util.Bool(q, "completo"), q.ContainsKey("linhas") ? Util.Lista(q, "linhas").ToArray() : null) } };
                    }
                case "tela-mudancas": return Telas.Mudancas(ConfigProjeto(Util.Str(p.Json(), "projeto")), Util.Str(p.Json(), "arquivo"));
                case "adaptacao-conferir":
                    {
                        var q = p.Json();
                        lock (trava) Adaptacoes.Marcar(Util.Str(ConfigProjeto(Util.Str(q, "projeto")), "_pasta"), Util.Str(q, "arquivo"), Util.Lista(q, "chaves"), Util.Bool(q, "conferido"));
                        return new Dictionary<string, object> { { "ok", true } };
                    }
                case "adaptacao-usar-base":
                    {
                        var q = p.Json();
                        var cfg = ConfigProjeto(Util.Str(q, "projeto"));
                        lock (trava) return Adaptacoes.UsarBase(cfg, Util.Str(cfg, "_pasta"), Util.Str(q, "arquivo"), Util.Str(q, "chave"));
                    }
                case "regra-testar": return Conversor.Testar(p.Json());
                case "regra-criar":
                    {
                        var q = p.Json();
                        var cfg = ConfigProjeto(Util.Str(q, "projeto"));
                        lock (trava) Conversor.Criar(Perfil.Por(Perfil.Carregar(), Util.Str(cfg, "perfil")), Util.Str(cfg, "_pasta"), q);
                        return new Dictionary<string, object> { { "ok", true } };
                    }
                case "regras":
                    {
                        var cfg = ConfigProjeto(Util.Str(p.Json(), "projeto"));
                        Perfil pf = Perfil.Por(Perfil.Carregar(), Util.Str(cfg, "perfil"));
                        return new Dictionary<string, object> { { "projeto", Util.Str(cfg, "nome") }, { "perfil", pf.Nome }, { "regras", Conversor.Listar(pf, Util.Str(cfg, "_pasta")) },
                            { "inventario", UltimoRelatorio(Util.Str(cfg, "_pasta")) } };
                    }
                case "regras-sugerir":
                case "regras-simular":
                    {
                        var q = p.Json();
                        var cfg = ConfigProjeto(Util.Str(q, "projeto"));
                        string pasta = Util.Str(cfg, "_pasta"), ult = UltimoRelatorio(pasta);
                        if (ult.Length == 0) throw new Exception("Gere o inventário do projeto antes de pedir sugestões.");
                        List<Dictionary<string, string>> inv = Util.LerCsv(Relatorio.ArqCsv(pasta, ult));
                        return rota == "regras-sugerir" ? Sugestoes.Sugerir(cfg, pasta, Adaptacoes.Alvos(inv)) : Sugestoes.Simular(cfg, pasta, Sugestoes.ParaSimular(inv), Util.ListaObj(q, "regras"));
                    }
                case "regras-criar":
                    {
                        var q = p.Json();
                        var cfg = ConfigProjeto(Util.Str(q, "projeto"));
                        lock (trava) Sugestoes.Criar(cfg, Util.Str(cfg, "_pasta"), Util.ListaObj(q, "regras"));
                        return new Dictionary<string, object> { { "ok", true } };
                    }
                case "regra-mudar":
                    {
                        var q = p.Json();
                        var cfg = ConfigProjeto(Util.Str(q, "projeto"));
                        lock (trava) Conversor.Mudar(Perfil.Por(Perfil.Carregar(), Util.Str(cfg, "perfil")), Util.Str(cfg, "_pasta"), Util.Str(q, "id"), Util.Str(q, "acao"), q);
                        return new Dictionary<string, object> { { "ok", true } };
                    }
                case "destino-info": return CopiaDestino.Info(Util.Str(p.Json(), "destino"));
                case "destino-copiar":
                    {
                        var q = p.Json();
                        return CopiaDestino.Copiar(Util.Str(q, "destino"), Util.Str(q, "nome"), Util.Str(q, "perfil"));
                    }
                case "merge-aplicar":
                    {
                        var q = p.Json();
                        SoUltimo(q);
                        string nome = Util.Str(q, "projeto");
                        lock (trava)
                            return new Dictionary<string, object> { { "arquivos", Merge.Aplicar(ConfigProjeto(nome), Path.Combine(App.PastaProjetos, Util.NomeSeguro(nome)),
                                Util.ListaObj(q, "arquivos").Select(x => new KeyValuePair<string, string>(Util.Str(x, "arquivo"), Util.Str(x, "hash")))) } };
                    }
                case "comparar-gravar":
                    {
                        var q = p.Json();
                        string nome = Util.Str(q, "projeto");
                        lock (trava)
                            return Comparador.Gravar(ConfigProjeto(nome), Path.Combine(App.PastaProjetos, Util.NomeSeguro(nome)), Util.Str(q, "arquivo"),
                                Util.Str(q, "lado"), Util.Lista(q, "linhas"), Util.Str(q, "hash"));
                    }
                case "projeto-travar": return TravarOrigem(p.Json());
                case "projeto-salvar": return SalvarProjeto(p.Json());
                case "projeto-renomear": return RenomearProjeto(p.Json());
                case "projeto-arquivar": return ArquivarProjeto(p.Json());
                case "projeto-excluir": return ExcluirProjeto(p.Json());
                case "encerrar":
                    App.EncerrarEmBreve();
                    return new Dictionary<string, object> { { "ok", true } };
                default: throw new Exception("Rota desconhecida: " + rota);
            }
        }

        static string ArqConfig { get { return Path.Combine(App.PastaDados, "config.json"); } }

        Dictionary<string, object> Estado()
        {
            var cfg = Util.LerJsonArquivo(ArqConfig);
            var sel = Util.Obj(cfg, "selecao");
            var projetos = new List<object>();
            if (Directory.Exists(App.PastaProjetos))
            {
                foreach (string d in Directory.GetDirectories(App.PastaProjetos).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    var pj = Util.LerJsonArquivo(Path.Combine(d, "projeto.json"));
                    var hist = Util.LerCsv(Path.Combine(d, "historico.csv"));
                    projetos.Add(new Dictionary<string, object>
                    {
                        { "nome", Util.Str(pj, "nome").Length > 0 ? Util.Str(pj, "nome") : Path.GetFileName(d) }, { "pasta", Path.GetFileName(d) },
                        { "arquivado", Util.Bool(pj, "arquivado") }, { "execucoes", hist.Count }, { "ultima", hist.Count > 0 ? hist[hist.Count - 1]["Data"] : "" }, { "config", Restaurado(pj) }
                    });
                }
            }
            return new Dictionary<string, object>
            {
                { "versao", App.Versao }, { "ultimoProjeto", Util.Str(cfg, "ultimoProjeto") }, { "selecao", Restaurado(sel) },
                { "projetos", projetos }, { "progresso", progresso.ParaJson() }, { "raiz", App.Raiz }, { "preferencias", Util.Obj(cfg, "preferencias") }
            };
        }

        /// <summary>Troca caminhos que nao existem mais (outro micro) pelo equivalente relativo a pasta do Take3, quando houver.</summary>
        static Dictionary<string, object> Restaurado(Dictionary<string, object> d)
        {
            var r = new Dictionary<string, object>(d);
            foreach (string k in new[] { "base", "origem", "destino" })
                if (d.ContainsKey(k)) r[k] = Util.Restaurar(Util.Str(d, k), Util.Str(d, k + "Rel"));
            return r;
        }

        internal static Dictionary<string, object> ComRelativos(Dictionary<string, object> d)
        {
            foreach (string k in new[] { "base", "origem", "destino" })
                if (d.ContainsKey(k)) d[k + "Rel"] = Util.Relativo(Util.Str(d, k));
            return d;
        }

        object EscolherPasta(Dictionary<string, object> q)
        {
            string titulo = Util.Str(q, "titulo"), inicial = Util.Str(q, "inicial");
            if (inicial.Length == 0) inicial = App.Raiz;
            string r = "";
            App.Ui.Invoke((MethodInvoker)delegate { r = SeletorPasta.Escolher(titulo.Length > 0 ? titulo : "Selecionar pasta", inicial); });
            return new Dictionary<string, object> { { "caminho", r } };
        }

        object Identificar(Dictionary<string, object> q)
        {
            string b = Util.Str(q, "base"), o = Util.Str(q, "origem"), d = Util.Str(q, "destino");
            lock (trava)
            {
                var cfg = Util.LerJsonArquivo(ArqConfig);
                cfg["selecao"] = ComRelativos(new Dictionary<string, object> { { "base", b }, { "origem", o }, { "destino", d } });
                Directory.CreateDirectory(App.PastaDados);
                Util.GravarJson(ArqConfig, cfg);
            }
            return Identificador.Identificar(b, o, d, q.ContainsKey("excluir") ? Util.Lista(q, "excluir") : null);
        }

        object Executar(Dictionary<string, object> q)
        {
            lock (trava)
            {
                if (progresso.Rodando) throw new Exception("Já existe um inventário em andamento.");
                string nome = Util.Str(q, "projeto").Trim();
                if (nome.Length == 0) throw new Exception("Informe o nome do projeto.");
                string pasta = Path.Combine(App.PastaProjetos, Util.NomeSeguro(nome));
                var op = new Opcoes
                {
                    Projeto = nome, Base = Util.Str(q, "base"), Origem = Util.Str(q, "origem"), Destino = Util.Str(q, "destino"),
                    RotuloOrigem = Padrao(Util.Str(q, "rotuloOrigem"), "Origem"), RotuloDestino = Padrao(Util.Str(q, "rotuloDestino"), "Destino"),
                    Modo = Util.Str(q, "modo") == "migracao" ? "migracao" : "versoes", Titulo = Util.Str(q, "titulo"),
                    PerfilId = Util.Str(q, "perfil"), SomentePacote = Util.Bool(q, "somentePacote"), Excluir = Util.Lista(q, "excluir"),
                    PastaProjeto = pasta
                };
                if (op.RotuloOrigem.Equals(op.RotuloDestino, StringComparison.OrdinalIgnoreCase)) throw new Exception("Os rótulos de origem e destino precisam ser diferentes.");
                Directory.CreateDirectory(pasta);
                bool travada = Util.Bool(Util.LerJsonArquivo(Path.Combine(pasta, "projeto.json")), "travarOrigem");
                var pj = new Dictionary<string, object>
                {
                    { "nome", nome }, { "base", op.Base }, { "origem", op.Origem }, { "destino", op.Destino },
                    { "rotuloOrigem", op.RotuloOrigem }, { "rotuloDestino", op.RotuloDestino }, { "modo", op.Modo }, { "titulo", op.Titulo },
                    { "perfil", op.PerfilId }, { "somentePacote", op.SomentePacote }, { "excluir", op.Excluir }, { "regrasVistas", Util.Lista(q, "regrasVistas") }
                };
                if (travada) pj["travarOrigem"] = true;
                Util.GravarJson(Path.Combine(pasta, "projeto.json"), ComRelativos(pj));
                var cfg = Util.LerJsonArquivo(ArqConfig);
                cfg["ultimoProjeto"] = nome;
                cfg["selecao"] = ComRelativos(new Dictionary<string, object> { { "base", op.Base }, { "origem", op.Origem }, { "destino", op.Destino } });
                Util.GravarJson(ArqConfig, cfg);

                progresso.Rodando = true; progresso.Concluido = false; progresso.Erro = ""; progresso.Relatorio = ""; progresso.Resumo = null;
                progresso.Projeto = Path.GetFileName(pasta); progresso.Fase = "Iniciando"; progresso.Pct = 0;
                // Pilha grande: a comparacao de arquivos muito diferentes usa recursao.
                var t = new Thread(delegate ()
                {
                    try
                    {
                        var res = new Motor(op, progresso).Executar();
                        progresso.Resumo = res;
                        progresso.Relatorio = "/r/" + Uri.EscapeDataString(Path.GetFileName(pasta)) + "/" + Uri.EscapeDataString(Util.Str(res, "Relatorio"));
                        progresso.Fase = "Concluído"; progresso.Pct = 100;
                    }
                    catch (Exception ex) { progresso.Erro = ex.Message; progresso.Fase = "Erro"; }
                    finally { progresso.Concluido = true; progresso.Rodando = false; }
                }, 64 * 1024 * 1024) { IsBackground = true, Name = "Take3-motor" };
                t.Start();
                return new Dictionary<string, object> { { "ok", true } };
            }
        }

        /// <summary>Preferencias do painel (tema, tour ja visto...), gravadas em dados\config.json.</summary>
        object Preferencia(Dictionary<string, object> q)
        {
            string chave = Util.Str(q, "chave");
            if (chave != "tema" && chave != "tourVisto") throw new Exception("Preferência desconhecida.");
            lock (trava)
            {
                var cfg = Util.LerJsonArquivo(ArqConfig);
                var pref = Util.Obj(cfg, "preferencias");
                pref[chave] = q.ContainsKey("valor") ? q["valor"] : null;
                cfg["preferencias"] = pref;
                Directory.CreateDirectory(App.PastaDados);
                Util.GravarJson(ArqConfig, cfg);
            }
            return new Dictionary<string, object> { { "ok", true } };
        }

        static string Padrao(string v, string p) { return v.Trim().Length == 0 ? p : v.Trim(); }

        static object Historico(string projeto)
        {
            string pasta = Path.Combine(App.PastaProjetos, Util.NomeSeguro(projeto));
            var itens = new List<object>();
            foreach (var h in Util.LerCsv(Path.Combine(pasta, "historico.csv")).AsEnumerable().Reverse())
            {
                string rel;
                h.TryGetValue("Relatorio", out rel);
                rel = rel ?? "";
                string csv = rel.EndsWith(".html") ? rel.Substring(0, rel.Length - 5) + ".csv" : "";
                var d = h.ToDictionary(k => k.Key, k => (object)k.Value);
                d["temHtml"] = rel.Length > 0 && (File.Exists(Path.Combine(pasta, "resultados", rel)) || File.Exists(Path.Combine(pasta, "resultados", csv)));
                d["temCsv"] = csv.Length > 0 && File.Exists(Path.Combine(pasta, "resultados", csv));
                d["url"] = "/r/" + Uri.EscapeDataString(Path.GetFileName(pasta)) + "/" + Uri.EscapeDataString(rel);
                d["urlCsv"] = "/r/" + Uri.EscapeDataString(Path.GetFileName(pasta)) + "/" + Uri.EscapeDataString(csv);
                itens.Add(d);
            }
            return new Dictionary<string, object> { { "itens", itens }, { "pasta", pasta } };
        }

        /// <summary>Exclui uma execucao: a linha do historico e os arquivos dela em resultados (os fontes nao sao tocados).</summary>
        object ExcluirExecucao(Dictionary<string, object> q)
        {
            string pasta = PastaDoProjeto(Util.NomeSeguro(Util.Str(q, "projeto").Trim()));
            string rel = Util.Str(q, "relatorio"), data = Util.Str(q, "data");
            lock (trava)
            {
                if (progresso.Rodando) throw new Exception("Aguarde: há um inventário em andamento.");
                string arqHist = Path.Combine(pasta, "historico.csv");
                var hist = Util.LerCsv(arqHist);
                string v;
                int pos = hist.FindIndex(h => (h.TryGetValue("Relatorio", out v) ? v : "") == rel && (h.TryGetValue("Data", out v) ? v : "") == data);
                if (pos < 0) throw new Exception("Execução não encontrada no histórico.");
                hist.RemoveAt(pos);
                // O CSV sai primeiro: se estiver aberto em outro programa, nada e alterado.
                // Arquivos ainda usados por outra linha do historico ficam.
                bool apagar = Relatorio.NomeValido(rel) && !hist.Any(h => (h.TryGetValue("Relatorio", out v) ? v : "") == rel);
                if (apagar)
                {
                    try { File.Delete(Relatorio.ArqCsv(pasta, rel)); }
                    catch (IOException) { throw new Exception("Feche o CSV desta execução (ele está aberto em outro programa) e tente de novo."); }
                }
                Util.GravarCsv(arqHist, Motor.ColunasHist, hist.Select(h => h.ToDictionary(k => k.Key, k => (object)k.Value)).Cast<IDictionary<string, object>>());
                if (apagar)
                    foreach (string f in new[] { Relatorio.ArqMeta(pasta, rel), Path.Combine(pasta, "resultados", rel) })
                        try { File.Delete(f); } catch { }
            }
            return new Dictionary<string, object> { { "ok", true } };
        }

        // ---------- Gerenciar projetos: renomear, arquivar e excluir ----------
        /// <summary>Acha a pasta do projeto pelo nome exato da pasta (nunca aceita caminho).</summary>
        static string PastaDoProjeto(string pasta)
        {
            if (string.IsNullOrWhiteSpace(pasta) || pasta.IndexOfAny(new[] { '\\', '/', ':' }) >= 0 || pasta.Contains("..")) throw new Exception("Projeto inválido.");
            string p = Path.Combine(App.PastaProjetos, pasta);
            if (!Directory.Exists(p) || !Dentro(p + "\\x", App.PastaProjetos)) throw new Exception("Projeto não encontrado.");
            return p;
        }

        void NaoEstaRodando(string pasta)
        {
            if (progresso.Rodando && string.Equals(progresso.Projeto, pasta, StringComparison.OrdinalIgnoreCase))
                throw new Exception("Este projeto está gerando um inventário agora. Aguarde terminar.");
        }

        /// <summary>Acoes do relatorio que mexem no projeto so valem no inventario mais recente: um antigo pode ser de outras pastas.</summary>
        static void SoUltimo(Dictionary<string, object> q)
        {
            string rel = Util.Str(q, "relatorio");
            if (rel.Length > 0 && rel != UltimoRelatorio(PastaDoProjeto(Util.NomeSeguro(Util.Str(q, "projeto").Trim()))))
                throw new Exception("Este não é o último inventário do projeto. Abra o mais recente pelo painel.");
        }

        /// <summary>Configuracao salva do projeto (projeto.json), com os caminhos restaurados.</summary>
        internal static Dictionary<string, object> ConfigProjeto(string nome)
        {
            nome = (nome ?? "").Trim();
            string arq = Path.Combine(App.PastaProjetos, Util.NomeSeguro(nome), "projeto.json");
            if (nome.Length == 0 || !File.Exists(arq)) throw new Exception("Projeto não encontrado: " + nome);
            var cfg = Restaurado(Util.LerJsonArquivo(arq));
            cfg["_pasta"] = Path.GetDirectoryName(arq); // so em memoria: os registros do projeto (associados.json)
            return cfg;
        }

        /// <summary>
        /// Acrescenta e remove padroes de "Fora da comparacao" do projeto. Com "relatorio", atualiza esse inventario (mesmo arquivo e data);
        /// sem ele, gera um novo com a configuracao salva.
        /// </summary>
        object Reprocessar(Dictionary<string, object> q)
        {
            string nome = Util.Str(q, "projeto").Trim();
            if (nome.Length == 0) throw new Exception("Projeto não informado.");
            string rel = Util.Str(q, "relatorio");
            Dictionary<string, object> pj;
            lock (trava)
            {
                string arq = Path.Combine(App.PastaProjetos, Util.NomeSeguro(nome), "projeto.json");
                if (!File.Exists(arq)) throw new Exception("Projeto não encontrado: " + nome);
                if (rel.Length > 0 && (!Relatorio.NomeValido(rel) || !File.Exists(Relatorio.ArqCsv(Path.GetDirectoryName(arq), rel))))
                    throw new Exception("Inventário não encontrado.");
                if (progresso.Rodando) throw new Exception("Já existe um inventário em andamento.");
                pj = Util.LerJsonArquivo(arq);
                var lista = Util.Lista(pj, "excluir");
                foreach (string pd in Util.Lista(q, "adicionar"))
                {
                    string t = pd.Trim();
                    if (t.Length > 0 && !lista.Any(x => x.Equals(t, StringComparison.OrdinalIgnoreCase))) lista.Add(t);
                }
                var sair = Util.Lista(q, "remover").Select(x => x.Trim()).ToList();
                lista.RemoveAll(x => sair.Any(y => y.Equals(x, StringComparison.OrdinalIgnoreCase)));
                pj["excluir"] = lista;
                Util.GravarJson(arq, pj);
            }
            if (rel.Length > 0)
            {
                string pasta = Path.Combine(App.PastaProjetos, Util.NomeSeguro(nome));
                var op = OpcoesRefazer(pasta, rel, PastasDaExecucao(pasta, rel, Relatorio.Meta(pasta, rel)), UltimoRelatorio(pasta));
                op.Excluir = Util.Lista(pj, "excluir");
                return Rodar(pasta, new List<Opcoes> { op }, new List<string>());
            }
            var cfg = Restaurado(pj);
            cfg["projeto"] = Util.Str(pj, "nome").Length > 0 ? Util.Str(pj, "nome") : nome;
            return Executar(cfg);
        }

        // ---------- Refazer inventarios (mesmas pastas e opcoes, analise atual) ----------
        /// <summary>Pastas usadas por uma execucao, achadas automaticamente quando o caminho guardado nao existe mais.</summary>
        static string[] PastasDaExecucao(string pastaProj, string rel, Dictionary<string, object> meta)
        {
            var r = new string[3];
            string[] ks = { "base", "origem", "destino" }, kv = { "base", "d6", "d13" };
            var ent = Util.Obj(meta, "entradas");
            var cam = Util.Obj(meta, "caminhos");
            var ver = Util.Obj(meta, "versoes");
            var pj = Restaurado(Util.LerJsonArquivo(Path.Combine(pastaProj, "projeto.json")));
            for (int i = 0; i < 3; i++)
            {
                // 1) caminho guardado; 2) o mesmo caminho relativo a pasta do Take3 (Take3 e fontes movidos juntos);
                // 3) pasta com o nome da versao ao lado das pastas atuais do projeto.
                string c = Util.Str(ent, ks[i]);
                if (c.Length == 0) c = Util.Str(cam, ks[i]);
                string guardado = c;
                if (c.Length > 0 && !PastaOk(c))
                {
                    string rest = Util.Restaurar(c, Util.Str(Util.Obj(meta, "entradasRel"), ks[i]));
                    c = PastaOk(rest) ? rest : "";
                }
                if (c.Length == 0)
                {
                    string nome = Util.Str(ver, kv[i]), atual = Util.Str(pj, ks[i]);
                    if (nome.Length > 0 && atual.Length > 0)
                    {
                        try
                        {
                            string pai = Path.GetDirectoryName(atual.TrimEnd('\\'));
                            if (Path.GetFileName(atual.TrimEnd('\\')).Equals(nome, StringComparison.OrdinalIgnoreCase)) c = atual;
                            else if (pai != null && Directory.Exists(Path.Combine(pai, nome))) c = Path.Combine(pai, nome);
                            else if (pai != null && Directory.Exists(Path.Combine(pai, nome, "Fontes"))) c = Path.Combine(pai, nome);
                        }
                        catch { }
                    }
                }
                if (c.Length == 0) c = guardado; // nao achou: mostra o caminho guardado como "nao encontrada"
                r[i] = c;
            }
            return r;
        }

        static bool PastaOk(string c) { return c.Length > 0 && !c.StartsWith("\\\\") && Directory.Exists(c); }

        static Dictionary<string, object> Pastas(string[] c)
        {
            return new Dictionary<string, object>
            {
                { "base", c[0] }, { "origem", c[1] }, { "destino", c[2] },
                { "existe", new Dictionary<string, object> { { "base", PastaOk(c[0]) }, { "origem", PastaOk(c[1]) }, { "destino", PastaOk(c[2]) } } }
            };
        }

        object RefazerInfo(Dictionary<string, object> q)
        {
            string pasta = PastaDoProjeto(Util.NomeSeguro(Util.Str(q, "projeto").Trim()));
            string rel = Util.Str(q, "relatorio");
            if (!Relatorio.NomeValido(rel) || !File.Exists(Relatorio.ArqCsv(pasta, rel))) throw new Exception("Inventário não encontrado.");
            var meta = Relatorio.Meta(pasta, rel);
            var r = Pastas(PastasDaExecucao(pasta, rel, meta));
            r["data"] = Util.Str(meta, "gerado");
            r["antigo"] = Util.Bool(meta, "antigo");
            r["versoes"] = Util.Obj(meta, "versoes");
            return r;
        }

        /// <summary>Opcoes para refazer uma execucao: as mesmas da execucao (ou do projeto, nas antigas), com as pastas informadas.</summary>
        Opcoes OpcoesRefazer(string pasta, string rel, string[] c, string ultimo)
        {
            var meta = Relatorio.Meta(pasta, rel);
            var pj = Util.LerJsonArquivo(Path.Combine(pasta, "projeto.json"));
            string[] nomes = { "BASE", "ORIGEM", "DESTINO" };
            for (int i = 0; i < 3; i++) if (!PastaOk(c[i])) throw new Exception("Pasta " + nomes[i] + " não encontrada: " + (c[i].Length > 0 ? c[i] : "(não informada)"));
            return new Opcoes
            {
                Projeto = Util.Str(pj, "nome").Length > 0 ? Util.Str(pj, "nome") : Util.Str(meta, "projeto"),
                Base = c[0], Origem = c[1], Destino = c[2],
                RotuloOrigem = Padrao(Util.Str(meta, "rotO"), "Origem"), RotuloDestino = Padrao(Util.Str(meta, "rotD"), "Destino"),
                Modo = Util.Str(meta, "modo") == "migracao" ? "migracao" : "versoes", Titulo = Util.Str(meta, "titulo"),
                PerfilId = Util.Str(meta, "perfilId"), SomentePacote = Util.Bool(meta, "pacote"), Excluir = Util.Lista(meta, "excluir"),
                PastaProjeto = pasta, Substituir = rel, SemMerge = rel != ultimo
            };
        }

        internal static string UltimoRelatorio(string pasta)
        {
            var h = Util.LerCsv(Path.Combine(pasta, "historico.csv"));
            string v;
            return h.Count > 0 && h[h.Count - 1].TryGetValue("Relatorio", out v) ? v : "";
        }

        object Refazer(Dictionary<string, object> q)
        {
            string pasta = PastaDoProjeto(Util.NomeSeguro(Util.Str(q, "projeto").Trim()));
            string rel = Util.Str(q, "relatorio");
            if (!Relatorio.NomeValido(rel) || !File.Exists(Relatorio.ArqCsv(pasta, rel))) throw new Exception("Inventário não encontrado.");
            var meta = Relatorio.Meta(pasta, rel);
            var c = PastasDaExecucao(pasta, rel, meta);
            // Pastas informadas pelo usuario (execucoes antigas ou pastas que mudaram de lugar).
            string[] ks = { "base", "origem", "destino" };
            for (int i = 0; i < 3; i++) if (Util.Str(q, ks[i]).Trim().Length > 0) c[i] = Util.Str(q, ks[i]).Trim();
            var op = OpcoesRefazer(pasta, rel, c, UltimoRelatorio(pasta));
            return Rodar(pasta, new List<Opcoes> { op }, new List<string>());
        }

        /// <summary>Refaz todas as execucoes cujas pastas ainda existem; as outras ficam como estao.</summary>
        object RefazerTodos(Dictionary<string, object> q)
        {
            string pasta = PastaDoProjeto(Util.NomeSeguro(Util.Str(q, "projeto").Trim()));
            string ultimo = UltimoRelatorio(pasta);
            var fila = new List<Opcoes>();
            var pulados = new List<string>();
            foreach (var h in Util.LerCsv(Path.Combine(pasta, "historico.csv")))
            {
                string rel, data;
                h.TryGetValue("Relatorio", out rel);
                h.TryGetValue("Data", out data);
                if (!Relatorio.NomeValido(rel) || !File.Exists(Relatorio.ArqCsv(pasta, rel))) continue;
                try { fila.Add(OpcoesRefazer(pasta, rel, PastasDaExecucao(pasta, rel, Relatorio.Meta(pasta, rel)), ultimo)); }
                catch (Exception ex) { pulados.Add(Relatorio.DataBr(data) + ": " + ex.Message); }
            }
            if (fila.Count == 0) throw new Exception("Nenhum inventário pode ser refeito: as pastas não existem mais." +
                (pulados.Count > 0 ? "\n" + string.Join("\n", pulados) : ""));
            return Rodar(pasta, fila, pulados);
        }

        /// <summary>Executa a fila em segundo plano, com o mesmo acompanhamento (api/progresso) do Gerar Inventario.</summary>
        object Rodar(string pasta, List<Opcoes> fila, List<string> pulados)
        {
            lock (trava)
            {
                if (progresso.Rodando) throw new Exception("Já existe um inventário em andamento.");
                progresso.Rodando = true; progresso.Concluido = false; progresso.Erro = ""; progresso.Relatorio = ""; progresso.Resumo = null;
                progresso.Projeto = Path.GetFileName(pasta); progresso.Fase = "Iniciando"; progresso.Pct = 0;
                var t = new Thread(delegate ()
                {
                    var feitos = new List<string>();
                    try
                    {
                        Dictionary<string, object> res = null;
                        for (int i = 0; i < fila.Count; i++)
                        {
                            var pr = fila.Count == 1 ? progresso : new Progresso();
                            var op = fila[i];
                            Thread vigia = null;
                            if (fila.Count > 1)
                            {
                                int n = i;
                                vigia = new Thread(delegate ()
                                {
                                    while (!pr.Concluido)
                                    {
                                        progresso.Fase = "Refazendo " + (n + 1) + " de " + fila.Count + " · " + pr.Fase;
                                        progresso.Pct = (int)((n * 100.0 + pr.Pct) / fila.Count);
                                        Thread.Sleep(200);
                                    }
                                }) { IsBackground = true };
                                vigia.Start();
                            }
                            try { res = new Motor(op, pr).Executar(); feitos.Add(Util.Str(res, "Data")); }
                            finally { if (pr != progresso) pr.Concluido = true; }
                            if (vigia != null) vigia.Join();
                        }
                        string url = "/r/" + Uri.EscapeDataString(Path.GetFileName(pasta)) + "/" + Uri.EscapeDataString(fila.Count == 1 ? fila[0].Substituir : UltimoRelatorio(pasta));
                        progresso.Relatorio = url;
                        string msg = feitos.Count == 1 ? "Inventário de " + Relatorio.DataBr(feitos[0]) + " refeito." : feitos.Count + " inventários refeitos.";
                        if (pulados.Count > 0) msg += " " + pulados.Count + (pulados.Count == 1 ? " ficou como estava" : " ficaram como estavam") + " (pastas não encontradas).";
                        progresso.Resumo = new Dictionary<string, object> { { "mensagem", msg }, { "refeitos", feitos.Count }, { "pulados", pulados }, { "url", url } };
                        progresso.Fase = "Concluído"; progresso.Pct = 100;
                    }
                    catch (Exception ex) { progresso.Erro = (feitos.Count > 0 ? feitos.Count + " refeito(s) antes do erro. " : "") + ex.Message; progresso.Fase = "Erro"; }
                    finally { progresso.Concluido = true; progresso.Rodando = false; }
                }, 64 * 1024 * 1024) { IsBackground = true, Name = "Take3-refazer" };
                t.Start();
                return new Dictionary<string, object> { { "ok", true } };
            }
        }

        /// <summary>Abre uma pasta local no Explorer (usado pelo relatorio). Recusa caminhos de rede e pastas inexistentes.</summary>
        object AbrirPasta(Dictionary<string, object> q)
        {
            string c = Util.Str(q, "caminho").Trim();
            if (c.Length == 0 || c.StartsWith("\\\\") || c.StartsWith("//") || !Path.IsPathRooted(c)) throw new Exception("Caminho inválido.");
            string cheio = Path.GetFullPath(c);
            if (!Directory.Exists(cheio)) throw new Exception("A pasta não existe mais neste computador: " + cheio);
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + cheio + "\"") { UseShellExecute = false });
            return new Dictionary<string, object> { { "ok", true } };
        }

        /// <summary>Grava os ajustes e as tres pastas no projeto, sem gerar inventario (cria o projeto se ainda nao existir).</summary>
        object SalvarProjeto(Dictionary<string, object> q)
        {
            string nome = Util.Str(q, "projeto").Trim();
            if (nome.Length == 0) throw new Exception("Informe o nome do projeto.");
            string rotO = Padrao(Util.Str(q, "rotuloOrigem"), "Origem"), rotD = Padrao(Util.Str(q, "rotuloDestino"), "Destino");
            if (rotO.Equals(rotD, StringComparison.OrdinalIgnoreCase)) throw new Exception("Os rótulos de origem e destino precisam ser diferentes.");
            lock (trava)
            {
                string pasta = Path.Combine(App.PastaProjetos, Util.NomeSeguro(nome));
                NaoEstaRodando(Path.GetFileName(pasta));
                Directory.CreateDirectory(pasta);
                string arq = Path.Combine(pasta, "projeto.json");
                var antigo = Util.LerJsonArquivo(arq);
                var pj = new Dictionary<string, object>
                {
                    { "nome", nome }, { "base", Util.Str(q, "base") }, { "origem", Util.Str(q, "origem") }, { "destino", Util.Str(q, "destino") },
                    { "rotuloOrigem", rotO }, { "rotuloDestino", rotD }, { "modo", Util.Str(q, "modo") == "migracao" ? "migracao" : "versoes" },
                    { "titulo", Util.Str(q, "titulo") }, { "perfil", Util.Str(q, "perfil") }, { "somentePacote", Util.Bool(q, "somentePacote") },
                    { "excluir", Util.Lista(q, "excluir") }, { "regrasVistas", Util.Lista(q, "regrasVistas") }
                };
                if (Util.Bool(antigo, "arquivado")) pj["arquivado"] = true;
                if (Util.Bool(antigo, "travarOrigem")) pj["travarOrigem"] = true;
                Util.GravarJson(arq, ComRelativos(pj));
            }
            return new Dictionary<string, object> { { "ok", true } };
        }

        /// <summary>Liga ou desliga a trava que impede o comparador de gravar na origem.</summary>
        object TravarOrigem(Dictionary<string, object> q)
        {
            string arq = Path.Combine(PastaDoProjeto(Util.NomeSeguro(Util.Str(q, "projeto").Trim())), "projeto.json");
            lock (trava)
            {
                var pj = Util.LerJsonArquivo(arq);
                if (Util.Bool(q, "travar")) pj["travarOrigem"] = true; else pj.Remove("travarOrigem");
                Util.GravarJson(arq, pj);
            }
            return new Dictionary<string, object> { { "ok", true } };
        }

        object RenomearProjeto(Dictionary<string, object> q)
        {
            string pasta = Util.Str(q, "pasta"), novo = Util.Str(q, "nome").Trim();
            if (novo.Length == 0) throw new Exception("Informe o novo nome.");
            lock (trava)
            {
                string atual = PastaDoProjeto(pasta);
                NaoEstaRodando(pasta);
                string novaPasta = Util.NomeSeguro(novo);
                string destino = Path.Combine(App.PastaProjetos, novaPasta);
                var pj = Util.LerJsonArquivo(Path.Combine(atual, "projeto.json"));
                string antigo = Util.Str(pj, "nome").Length > 0 ? Util.Str(pj, "nome") : pasta;
                if (!novaPasta.Equals(pasta, StringComparison.OrdinalIgnoreCase))
                {
                    if (Directory.Exists(destino)) throw new Exception("Já existe um projeto com esse nome.");
                    Directory.Move(atual, destino);
                    atual = destino;
                }
                pj["nome"] = novo;
                Util.GravarJson(Path.Combine(atual, "projeto.json"), pj);
                var cfg = Util.LerJsonArquivo(ArqConfig);
                if (Util.Str(cfg, "ultimoProjeto").Equals(antigo, StringComparison.OrdinalIgnoreCase)) { cfg["ultimoProjeto"] = novo; Util.GravarJson(ArqConfig, cfg); }
            }
            return new Dictionary<string, object> { { "ok", true }, { "nome", novo } };
        }

        object ArquivarProjeto(Dictionary<string, object> q)
        {
            lock (trava)
            {
                string atual = PastaDoProjeto(Util.Str(q, "pasta"));
                var pj = Util.LerJsonArquivo(Path.Combine(atual, "projeto.json"));
                if (Util.Str(pj, "nome").Length == 0) pj["nome"] = Path.GetFileName(atual);
                pj["arquivado"] = Util.Bool(q, "arquivado");
                Util.GravarJson(Path.Combine(atual, "projeto.json"), pj);
            }
            return new Dictionary<string, object> { { "ok", true } };
        }

        object ExcluirProjeto(Dictionary<string, object> q)
        {
            string pasta = Util.Str(q, "pasta");
            lock (trava)
            {
                string atual = PastaDoProjeto(pasta);
                NaoEstaRodando(pasta);
                var pj = Util.LerJsonArquivo(Path.Combine(atual, "projeto.json"));
                string nome = Util.Str(pj, "nome").Length > 0 ? Util.Str(pj, "nome") : pasta;
                Directory.Delete(atual, true);
                var cfg = Util.LerJsonArquivo(ArqConfig);
                if (Util.Str(cfg, "ultimoProjeto").Equals(nome, StringComparison.OrdinalIgnoreCase)) { cfg.Remove("ultimoProjeto"); Util.GravarJson(ArqConfig, cfg); }
            }
            return new Dictionary<string, object> { { "ok", true } };
        }    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
