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
            if (tam > 4 * 1024 * 1024) return null;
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
                // Acoes so com o cabecalho proprio do painel (um site externo nao consegue envia-lo).
                string marca;
                if (p.Metodo == "POST" && (!p.Cab.TryGetValue("X-Take3", out marca) || marca != "1")) { st = 403; corpo = J("origem"); return; }
                corpo = J(Api(p));
                return;
            }
            if (p.Caminho.StartsWith("/r/"))
            {
                string[] partes = p.Caminho.Substring(3).Split('/');
                string arq = partes.Length == 2 ? Path.Combine(App.PastaProjetos, partes[0], "resultados", partes[1]) : "";
                if (!Dentro(arq, App.PastaProjetos) || !File.Exists(arq)) { st = 404; tipo = "text/plain; charset=utf-8"; corpo = Util.Utf8.GetBytes("Relatório não encontrado."); return; }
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

        static Dictionary<string, object> ComRelativos(Dictionary<string, object> d)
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
            return Identificador.Identificar(b, o, d);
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
                var pj = new Dictionary<string, object>
                {
                    { "nome", nome }, { "base", op.Base }, { "origem", op.Origem }, { "destino", op.Destino },
                    { "rotuloOrigem", op.RotuloOrigem }, { "rotuloDestino", op.RotuloDestino }, { "modo", op.Modo }, { "titulo", op.Titulo },
                    { "perfil", op.PerfilId }, { "somentePacote", op.SomentePacote }, { "excluir", op.Excluir }, { "regrasVistas", Util.Lista(q, "regrasVistas") }
                };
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
                d["temHtml"] = rel.Length > 0 && File.Exists(Path.Combine(pasta, "resultados", rel));
                d["temCsv"] = csv.Length > 0 && File.Exists(Path.Combine(pasta, "resultados", csv));
                d["url"] = "/r/" + Uri.EscapeDataString(Path.GetFileName(pasta)) + "/" + Uri.EscapeDataString(rel);
                d["urlCsv"] = "/r/" + Uri.EscapeDataString(Path.GetFileName(pasta)) + "/" + Uri.EscapeDataString(csv);
                itens.Add(d);
            }
            return new Dictionary<string, object> { { "itens", itens }, { "pasta", pasta } };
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
