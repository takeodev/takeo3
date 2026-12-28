// Take3 - testes de regressao da juncao, do conversor e da conferencia de estrutura. Rodar com codigo-fonte\testar.bat.
// Criado por Takeo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    internal static class Testes
    {
        static int falhas, sequencia;

        static int Main()
        {
            App.PastaPerfis = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app", "perfis");
            App.PastaProjetos = Path.GetTempPath();
            JuncaoSemRepetir();
            JuncaoAleatoria();
            BlocoPerto();
            ConversorComTexto();
            EstruturaSoCodigo();
            Console.WriteLine(falhas == 0 ? "Todos os testes passaram." : falhas + " teste(s) falharam.");
            return falhas == 0 ? 0 : 1;
        }

        static void Conferir(string nome, bool ok, string detalhe)
        {
            if (!ok) falhas++;
            Console.WriteLine((ok ? "ok     " : "FALHOU ") + nome + (detalhe.Length > 0 ? " (" + detalhe + ")" : ""));
        }

        static string[] L(string s) { return s.Split('|'); }

        static ResultadoJuncao Juntar(IEnumerable<string> b, IEnumerable<string> destino, IEnumerable<string> origem)
        {
            return Diff.Juntar(b.ToArray(), destino.ToArray(), origem.ToArray(), "D", "BASE", "O");
        }

        /// <summary>Resultado com os conflitos resolvidos pelo destino.</summary>
        static List<string> PeloDestino(List<string> linhas)
        {
            var r = new List<string>();
            int parte = 0;
            foreach (string s in linhas)
            {
                if (s.StartsWith("<<<<<<< ")) parte = 1;
                else if (parte == 1 && s.StartsWith("||||||| ")) parte = 2;
                else if (parte == 2 && s.StartsWith(">>>>>>> ")) parte = 0;
                else if (parte != 2) r.Add(s);
            }
            return r;
        }

        // Destinos que ja tem a insercao da origem, com linhas repetidas em volta. A juncao antiga incluia o bloco de novo, sem marcar conflito.
        static void JuncaoSemRepetir()
        {
            string[][] casos =
            {
                new[] { "|end;|end;|end;|end;|b0|end;|begin", "|end;|end;|end;|end;|end;|b0|end;||x := 3;|end;|begin",
                    "|end;|end;|end;|end;|end;|begin|end;|b0|end;||x := 3;|end;|begin" },
                new[] { "b0|x := 3;|b1|end;|end;|begin||end;|b2|b3", "x := 3;|b1|end;|end;|end;|begin||end;|b2|b3", "x := 3;|b1|end;|end;|b3" }
            };
            foreach (string[] c in casos)
                Conferir("insercao presente nos dois lados nao repete", PeloDestino(Juntar(L(c[0]), L(c[2]), L(c[1])).Linhas).SequenceEqual(L(c[2])), "");
        }

        static string Linha(Random r, string marca)
        {
            int k = r.Next(10);
            return k < 3 ? "end;" : k < 5 ? "" : k < 7 ? "begin" : k < 8 ? "x := " + r.Next(4) + ";" : marca + sequencia++;
        }

        static List<string> Mudar(Random r, List<string> x, int vezes, string marca)
        {
            var l = new List<string>(x);
            for (int v = 0; v < vezes; v++)
            {
                int p = r.Next(l.Count + 1), tipo = r.Next(3), u = Math.Min(p, l.Count - 1);
                if (tipo == 0 || l.Count == 0) for (int i = 1 + r.Next(5); i > 0; i--) l.Insert(p, Linha(r, marca));
                else if (tipo == 1) l.RemoveRange(u, Math.Min(1 + r.Next(3), l.Count - u));
                else l[u] = Linha(r, marca);
            }
            return l;
        }

        // O destino e a origem com mais alteracoes: resolvendo os conflitos por ele, o resultado deve ser o proprio destino. Alguns casos nao tem
        // resposta unica (o destino desfez algo da origem); o limite e o medido na versao 2.1.0 e so pode diminuir.
        static void JuncaoAleatoria()
        {
            const int Casos = 20000, Limite = 576;
            int errados = 0, identidades = 0;
            for (int s = 0; s < Casos; s++)
            {
                var r = new Random(s);
                sequencia = 0;
                var b = new List<string>();
                for (int n = 8 + r.Next(30); n > 0; n--) b.Add(Linha(r, "b"));
                List<string> x = Mudar(r, b, 1 + r.Next(4), "o"), d = Mudar(r, x, r.Next(4), "d");
                if (!PeloDestino(Juntar(b, d, x).Linhas).SequenceEqual(d)) errados++;
                foreach (ResultadoJuncao j in new[] { Juntar(b, x, b), Juntar(b, b, x), Juntar(b, x, x) })
                    if (j.Blocos > 0 || !j.Linhas.SequenceEqual(x)) identidades++;
            }
            Conferir("x+base, base+x e x+x dao x", identidades == 0, identidades + " diferentes");
            Conferir("juncao aleatoria", errados <= Limite, errados + " de " + Casos + ", limite " + Limite);
        }

        static void BlocoPerto()
        {
            string[] b = L("a|b|c|d|e|f");
            ResultadoJuncao j = Juntar(b, L("a|b|c|d|e|novo1;|novo2;|f"), L("a|novo1;|novo2;|b|c|d|e|f"));
            Conferir("bloco que ja existe perto vira conflito", j.Blocos == 1, j.Blocos + " blocos");
            j = Juntar(b, L("a|b|c|d|e|outro;|f"), L("a|novo1;|novo2;|b|c|d|e|f"));
            Conferir("bloco inedito entra sem conflito", j.Blocos == 0 && j.Linhas.Count == 9, "");
        }

        static string PastaTemp()
        {
            string p = Path.Combine(Path.GetTempPath(), "take3-testes-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(p);
            return p;
        }

        static string Converter(string pasta, string linha)
        {
            string[] b = { "begin", "end;" }, o = { "begin", linha, "end;" };
            var r = Conversor.Levar(new Perfil { Pasta = pasta }, pasta, "O", "D", b, o, b, 1, 2, 1, 1);
            return string.Join("|", ((System.Collections.IEnumerable)r["linhas"]).Cast<object>().Select(Convert.ToString));
        }

        static void ConversorComTexto()
        {
            string p = PastaTemp();
            try
            {
                File.WriteAllText(Path.Combine(p, "conversao.json"), "{\"regras\":[{\"id\":\"t\",\"nome\":\"T\",\"tipo\":\"auto\",\"onde\":\"codigo\"," +
                    "\"de\":\"\\\\bAssignFile\\\\(\\\\s*(\\\\w+)\\\\s*,\\\\s*([^;]+)\\\\)\\\\s*;\",\"para\":\"Abrir($1, $2);\"}]}");
                string r = Converter(p, "AssignFile(arq, pasta + 'aviso.txt');");
                Conferir("regra atravessa texto entre aspas", r.Contains("Abrir(arq, pasta + 'aviso.txt');"), r);
                r = Converter(p, "s := 'AssignFile(a, b);';");
                Conferir("texto entre aspas nao e convertido", !r.Contains("Abrir"), r);
                r = Converter(p, "AssignFile(arq, {pasta} nome);");
                Conferir("comentario no meio continua fora", !r.Contains("Abrir"), r);
            }
            finally { Directory.Delete(p, true); }
        }

        static void EstruturaSoCodigo()
        {
            string p = PastaTemp();
            try
            {
                foreach (string v in new[] { "b", "o", "d" })
                {
                    Directory.CreateDirectory(Path.Combine(p, v));
                    File.WriteAllText(Path.Combine(p, v, "a.pas"), "");
                    if (v == "d") continue;
                    foreach (string f in new[] { "a.cfg", "a.dof", "a.kof", "fora.pas" }) File.WriteAllText(Path.Combine(p, v, f), "");
                }
                var r = Identificador.Identificar(Path.Combine(p, "b"), Path.Combine(p, "o"), Path.Combine(p, "d"), new List<string> { "fora*" });
                var e = (Dictionary<string, object>)r["estrutura"];
                object pct = e == null ? null : ((Dictionary<string, object>)e["destino"])["pct"];
                Conferir("estrutura conta so codigo e respeita as exclusoes", Convert.ToInt32(pct) == 100, pct + "%");
            }
            finally { Directory.Delete(p, true); }
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
