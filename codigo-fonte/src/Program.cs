// Take3 - inventario de merge em 3 vias. Programa principal: sem janela de prompt, icone na bandeja e painel no navegador.
// Criado por Takeo.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

[assembly: AssemblyTitle("Take3")]
[assembly: AssemblyDescription("Take3 - inventário de merge em 3 vias. Criado por Takeo.")]
[assembly: AssemblyProduct("Take3")]
[assembly: AssemblyCompany("FTM Takeo")]
[assembly: AssemblyCopyright("Criado por Takeo")]
[assembly: AssemblyVersion("2.1.0.0")]
[assembly: AssemblyFileVersion("2.1.0.0")]

namespace Take3
{
    internal static class App
    {
        public const string Versao = "2.1.0";
        const int PortaPreferida = 47913;
        public static string Raiz, PastaApp, PastaWeb, PastaPerfis, PastaDados, PastaProjetos;
        public static Control Ui;
        static Servidor servidor;
        static NotifyIcon icone;

        [STAThread]
        static int Main(string[] args)
        {
            Raiz = Path.GetDirectoryName(Path.GetFullPath(Application.ExecutablePath));
            PastaApp = Path.Combine(Raiz, "app");
            PastaWeb = Path.Combine(PastaApp, "web");
            PastaPerfis = Path.Combine(PastaApp, "perfis");
            PastaDados = Path.Combine(Raiz, "dados");
            PastaProjetos = Path.Combine(PastaDados, "projetos");
            Ocultar(PastaApp);
            Ocultar(PastaDados);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (!File.Exists(Path.Combine(PastaWeb, "index.html")))
            {
                MessageBox.Show("A pasta \"app\" não foi encontrada ao lado do Take3.exe.\n\nCopie a pasta Take3 inteira (Take3.exe, app e dados).",
                    "Take3", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            if (args.Length > 0 && args[0].Equals("--inventario", StringComparison.OrdinalIgnoreCase)) return LinhaDeComando(args);
            if (args.Length > 0 && args[0].Equals("--merge", StringComparison.OrdinalIgnoreCase)) return MergeSemPainel(args);

            bool primeiro;
            using (var mutex = new Mutex(true, "Take3_" + Util.HashCurto(Raiz.ToLowerInvariant()), out primeiro))
            {
                if (!primeiro)
                {
                    // Ja esta aberto: so mostra o painel de novo.
                    int p = Util.Int(LerTexto(Path.Combine(PastaDados, "porta.txt")).Trim());
                    if (p > 0) AbrirPainel(p);
                    return 0;
                }
                Directory.CreateDirectory(PastaProjetos);
                Ui = new Control();
                IntPtr forcaHandle = Ui.Handle;
                servidor = new Servidor();
                int porta = servidor.Iniciar(PortaPreferida);
                File.WriteAllText(Path.Combine(PastaDados, "porta.txt"), porta.ToString());
                CriarIcone(porta);
                if (Array.IndexOf(args, "--sem-navegador") < 0) AbrirPainel(porta);
                Application.Run();
                servidor.Parar();
                icone.Visible = false;
                icone.Dispose();
                try { File.Delete(Path.Combine(PastaDados, "porta.txt")); } catch { }
            }
            return 0;
        }

        /// <summary>Oculta pastas que só o Take3 usa (continuam sendo copiadas junto com a pasta do programa).</summary>
        static void Ocultar(string pasta)
        {
            try
            {
                Directory.CreateDirectory(pasta);
                var a = File.GetAttributes(pasta);
                if ((a & FileAttributes.Hidden) == 0) File.SetAttributes(pasta, a | FileAttributes.Hidden);
            }
            catch { }
        }

        static string LerTexto(string f) { try { return File.Exists(f) ? File.ReadAllText(f) : ""; } catch { return ""; } }

        static void AbrirPainel(int porta)
        {
            try { Process.Start("http://127.0.0.1:" + porta + "/"); }
            catch (Exception ex) { MessageBox.Show("Não foi possível abrir o navegador.\nEndereço do painel: http://127.0.0.1:" + porta + "/\n\n" + ex.Message, "Take3"); }
        }

        static void CriarIcone(int porta)
        {
            var menu = new ContextMenuStrip();
            var abrir = new ToolStripMenuItem("Abrir o painel do Take3", null, delegate { AbrirPainel(porta); });
            abrir.Font = new Font(abrir.Font, FontStyle.Bold);
            menu.Items.Add(abrir);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Encerrar o Take3", null, delegate { Application.ExitThread(); }));
            Icon ic;
            try { ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { ic = SystemIcons.Application; }
            icone = new NotifyIcon { Icon = ic, Text = "Take3 · inventário de merge em 3 vias", ContextMenuStrip = menu, Visible = true };
            icone.DoubleClick += delegate { AbrirPainel(porta); };
            icone.BalloonTipTitle = "Take3 em execução";
            icone.BalloonTipText = "O painel abriu no navegador. Para encerrar, use o botão Encerrar no painel ou este ícone.";
            icone.ShowBalloonTip(4000);
        }

        /// <summary>Chamado pelo painel (botao Encerrar): responde ao navegador e fecha logo depois.</summary>
        public static void EncerrarEmBreve()
        {
            var t = new System.Threading.Timer(delegate { Ui.BeginInvoke((MethodInvoker)Application.ExitThread); }, null, 400, Timeout.Infinite);
            GC.KeepAlive(t);
            temporizador = t;
        }
        static System.Threading.Timer temporizador;

        /// <summary>
        /// Uso sem painel (automacao): Take3.exe --inventario "projeto" "base" "origem" "destino" [rotuloOrigem rotuloDestino].
        /// Gera em dados\projetos\&lt;projeto&gt; e grava o resultado em dados\ultimo-inventario.log.
        /// </summary>
        static int LinhaDeComando(string[] a)
        {
            string log = Path.Combine(PastaDados, "ultimo-inventario.log");
            Directory.CreateDirectory(PastaDados);
            int codigo = 0;
            var t = new Thread(delegate ()
            {
                try
                {
                    if (a.Length < 5) throw new Exception("Uso: Take3.exe --inventario \"projeto\" \"base\" \"origem\" \"destino\" [rotuloOrigem rotuloDestino]");
                    var id = Identificador.Identificar(a[2], a[3], a[4], null);
                    var op = new Opcoes
                    {
                        Projeto = a[1], Base = a[2], Origem = a[3], Destino = a[4],
                        RotuloOrigem = a.Length > 5 ? a[5] : Util.Str(id, "rotuloOrigem"), RotuloDestino = a.Length > 6 ? a[6] : Util.Str(id, "rotuloDestino"),
                        Modo = Util.Str(id, "modo"), Titulo = Util.Str(id, "titulo"), PerfilId = Util.Str(id, "perfil"),
                        Excluir = Util.Lista(id, "excluir"), PastaProjeto = Path.Combine(PastaProjetos, Util.NomeSeguro(a[1]))
                    };
                    var sw = Stopwatch.StartNew();
                    var res = new Motor(op, null).Executar();
                    res["Segundos"] = Math.Round(sw.Elapsed.TotalSeconds, 1);
                    File.WriteAllText(log, Util.Json(res), Util.Utf8);
                }
                catch (Exception ex) { File.WriteAllText(log, "ERRO: " + ex, Util.Utf8); codigo = 2; }
            }, 64 * 1024 * 1024);
            t.Start();
            t.Join();
            return codigo;
        }

        /// <summary>
        /// Merge assistido sem painel: Take3.exe --merge "projeto" [--gravar]. Usa a configuracao e o ultimo inventario do projeto. O resultado vai para
        /// dados\projetos\&lt;projeto&gt;\merge-pendente.json. Codigo de saida: 0 nada pendente, 1 ha decisoes pendentes, 2 erro.
        /// </summary>
        static int MergeSemPainel(string[] a)
        {
            string log = Path.Combine(PastaDados, "ultimo-merge.log");
            Directory.CreateDirectory(PastaDados);
            int codigo = 0;
            var t = new Thread(delegate ()
            {
                try
                {
                    if (a.Length < 2) throw new Exception("Uso: Take3.exe --merge \"projeto\" [--gravar]");
                    var cfg = Servidor.ConfigProjeto(a[1]);
                    string pasta = Util.Str(cfg, "_pasta"), ult = Servidor.UltimoRelatorio(pasta);
                    if (ult.Length == 0) throw new Exception("Gere o inventário do projeto antes (--inventario ou pelo painel).");
                    var r = Merge.SemPainel(cfg, pasta, Util.LerCsv(Relatorio.ArqCsv(pasta, ult)), Array.IndexOf(a, "--gravar") > 0);
                    r["projeto"] = a[1];
                    r["inventario"] = ult;
                    string arq = Path.Combine(pasta, "merge-pendente.json");
                    Util.GravarJson(arq, r);
                    int n = ((System.Collections.ICollection)r["pendentes"]).Count;
                    codigo = n > 0 ? 1 : 0;
                    File.WriteAllText(log, n + " arquivo(s) pendente(s). Detalhes em " + arq, Util.Utf8);
                }
                catch (Exception ex) { File.WriteAllText(log, "ERRO: " + ex, Util.Utf8); codigo = 2; }
            }, 64 * 1024 * 1024);
            t.Start();
            t.Join();
            return codigo;
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
