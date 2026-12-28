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
            CriterioUnico();
            RecuoDaOrigem();
            SugestaoDeJuncao();
            MergeDoProjeto();
            CicloDoMerge();
            Renomeado();
            RegraNova();
            SemPainel();
            NovaVersao();
            PastaAppRecriada();
            SugestaoAceita();
            AcrescimoNosDoisLados();
            RegraDepoisDoPonto();
            ArquivoLocal();
            LinhaDeComando();
            LinhasParecidas();
            RegrasDoProjeto();
            AlertasDeAdaptacao();
            AdaptacaoConferida();
            SugerirRegras();
            SugestoesNoProjeto();
            MudancasDaTela();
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
            var r = Conversor.Levar(new Perfil { Pasta = pasta }, pasta, "a.pas", "O", "D", b, o, b, 1, 2, 1, 1);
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

        static Dictionary<string, object> Inteiro(string pasta, string[] b, string[] o, string[] d)
        {
            return Conversor.Levar(new Perfil { Pasta = pasta }, pasta, "a.pas", "O", "D", b, o, d, 0, o.Length, 0, d.Length);
        }

        static JuncaoConvertida Convertida(string pasta, string b, string o, string d)
        {
            return Conversor.Juntar(Conversor.Regras(new Perfil { Pasta = pasta }, pasta), L(b), L(o), L(d), "O", "BASE", "D");
        }

        // Inventario (Motor) e arquivo inteiro no comparador: mesmo numero de conflitos, sem contar recuo nem o que as regras ja convertem.
        static void CriterioUnico()
        {
            string p = PastaTemp();
            try
            {
                string regra = "{\"regras\":[{\"id\":\"c\",\"nome\":\"C\",\"tipo\":\"auto\",\"onde\":\"codigo\",\"de\":\"\\\\bCorVelha\\\\b\",\"para\":\"CorNova\"}]}";
                string b = "begin|  CorVelha := 1;|  a;|  b;|  Valor := 1;|end;|resto;", o = "begin|  CorVelha := 2;|  a;|  b;|  Valor := 2;|end;|resto;",
                    d = "begin|    CorNova := 2;|  a;|  b;|  Valor := 3;|end;|resto;";
                File.WriteAllText(Path.Combine(p, "conversao.json"), regra);
                foreach (string v in new[] { "b", "o", "d" })
                {
                    Directory.CreateDirectory(Path.Combine(p, v));
                    File.WriteAllLines(Path.Combine(p, v, "a.pas"), L(v == "b" ? b : v == "o" ? o : d));
                    File.WriteAllLines(Path.Combine(p, v, "feito.pas"), L(v == "b" ? "x;|CorVelha := 1;|y;" : v == "o" ? "x;|CorVelha := 2;|y;" : "x;|  CorNova := 2;|y;"));
                    // Destino ainda sem converter: a mudanca da origem entra, sem conflito.
                    File.WriteAllLines(Path.Combine(p, v, "cru.pas"), L(v == "b" ? "x;|CorVelha := 1;|y;|z;|w;" : v == "o" ? "x;|CorVelha := 2;|y;|z;|w;" : "x;|CorVelha := 1;|y;|z;|w2;"));
                }
                var op = new Opcoes { Projeto = "t", Base = Path.Combine(p, "b"), Origem = Path.Combine(p, "o"), Destino = Path.Combine(p, "d"), PastaProjeto = p, PerfilId = "delphi" };
                new Motor(op, null).Executar();
                var csv = Util.LerCsv(Directory.GetFiles(Path.Combine(p, "resultados"), "inventario_*.csv")[0]).ToDictionary(x => x["Arquivo"]);
                var r = Inteiro(p, L(b), L(o), L(d));
                Conferir("inventario e arquivo inteiro contam os mesmos conflitos", csv["a.pas"]["Conflitos"] == "1" && Convert.ToString(r["conflitos"]) == "1",
                    csv["a.pas"]["Conflitos"] + " e " + r["conflitos"]);
                Conferir("destino que ja tem as mudancas nao exige acao", csv["feito.pas"]["Classe"] == "A-ja-incluido", csv["feito.pas"]["Classe"]);
                Conferir("linha ainda sem converter no destino nao vira conflito", csv["cru.pas"]["Classe"] == "C-merge-automatico", csv["cru.pas"]["Classe"]);
            }
            finally { Directory.Delete(p, true); }
        }

        static void RecuoDaOrigem()
        {
            string p = PastaTemp();
            try
            {
                string b = "ini|  a;|  b;|x|  c;|fim", o = "ini|  try|    a;|    b;|  end;|x|  c;|fim";
                string r = string.Join("|", Convertida(p, b, o, "ini|  a;|  b;|x|  d;|fim").Linhas);
                Conferir("recuo mudado so na origem vale", r == "ini|  try|    a;|    b;|  end;|x|  d;|fim", r);
                r = string.Join("|", Convertida(p, b, o, "ini|      a;|      b;|x|  c;|fim").Linhas);
                Conferir("recuo mudado no destino fica", r.Contains("|      a;|      b;|"), r);
                r = string.Join("|", Convertida(p, "ini|  a;|  c;|fim", "ini|  a;|  novo;|  c;|fim", "ini|    a;|    c;|fim").Linhas);
                Conferir("bloco novo segue o recuo do destino", r == "ini|    a;|    novo;|    c;|fim", r);
            }
            finally { Directory.Delete(p, true); }
        }

        static void SugestaoDeJuncao()
        {
            string p = PastaTemp();
            try
            {
                Decisao c = Convertida(p, "ini|a;|b;|c;|fim", "ini|a;|b;|novo;|c;|fim", "ini|fim").Decisoes.Single();
                Conferir("um removeu e o outro acrescentou: sugere a juncao", c.Sugestao != null && string.Join("|", c.Sugestao) == "novo;", c.Sugestao == null ? "sem" : string.Join("|", c.Sugestao));
                c = Convertida(p, "ini|a;|fim", "ini|b;|fim", "ini|c;|fim").Decisoes.Single();
                Conferir("troca nos dois lados: sem sugestao", c.Sugestao == null, "");
                c = Convertida(p, "ini||fim", "ini|novo;|fim", "ini|fim").Decisoes.Single();
                Conferir("linha em branco nao impede a sugestao", c.Sugestao != null && string.Join("|", c.Sugestao) == "novo;", "");
            }
            finally { Directory.Delete(p, true); }
        }

        // Merge do projeto: grava so o que nao tem decisao, com backup, e nunca aceita marcador de conflito.
        static void MergeDoProjeto()
        {
            string p = PastaTemp();
            try
            {
                foreach (string v in new[] { "b", "o", "d" })
                {
                    Directory.CreateDirectory(Path.Combine(p, v));
                    File.WriteAllLines(Path.Combine(p, v, "livre.pas"), L(v == "b" ? "a;|b;|c;|d;" : v == "o" ? "a;|b;|c;|d2;" : "a2;|b;|c;|d;"));
                    File.WriteAllLines(Path.Combine(p, v, "duvida.pas"), L(v == "b" ? "a;|b;|c;" : v == "o" ? "a;|b1;|c;" : "a;|b2;|c;"));
                }
                var cfg = new Dictionary<string, object> { { "base", Path.Combine(p, "b") }, { "origem", Path.Combine(p, "o") }, { "destino", Path.Combine(p, "d") },
                    { "perfil", "delphi" } };
                var previa = Merge.Previa(cfg, p, new[] { "livre.pas", "duvida.pas" });
                Conferir("previa separa o que precisa de decisao", Util.Str(previa[0], "decisoes") == "0" && Util.Str(previa[1], "decisoes") == "1", "");
                var r = Merge.Aplicar(cfg, p, previa.Select(x => new KeyValuePair<string, string>(Util.Str(x, "arquivo"), Util.Str(x, "hash"))));
                Conferir("grava so o arquivo sem decisao, com backup", File.ReadAllLines(Path.Combine(p, "d", "livre.pas")).SequenceEqual(L("a2;|b;|c;|d2;"))
                    && File.ReadAllLines(Path.Combine(p, "d", "duvida.pas")).SequenceEqual(L("a;|b2;|c;")) && File.Exists(Util.Str(r[0], "backup")), "");
                string erro = "";
                try { Comparador.Gravar(cfg, p, "duvida.pas", "destino", new List<string> { "a;", "<<<<<<< D", "b;" }, Util.Str(previa[1], "hash")); }
                catch (Exception e) { erro = e.Message; }
                Conferir("gravar recusa marcador de conflito", erro.Contains("linha 2"), erro);
            }
            finally { Directory.Delete(p, true); }
        }

        static Dictionary<string, Dictionary<string, string>> Inventario(string p, string b, string o, string d)
        {
            var op = new Opcoes { Projeto = "t", Base = b, Origem = o, Destino = d, PastaProjeto = p, PerfilId = "delphi", Modo = "versoes" };
            var r = new Motor(op, null).Executar();
            return Util.LerCsv(Path.Combine(p, "resultados", Util.Str(r, "Csv"))).ToDictionary(x => x["Arquivo"]);
        }

        static string Erro(Action a) { try { a(); return ""; } catch (Exception e) { return e.Message; } }

        // Resolver, perder a marca quando o arquivo muda, copiar novos e binarios, conferir e concluir.
        // Gravada a sugestao, o proximo inventario conta o trecho como incluido. O que ainda e duvida continua conflito.
        static void SugestaoAceita()
        {
            string p = PastaTemp();
            try
            {
                string[][] casos =
                {
                    new[] { "a origem acrescentou e o destino removeu", "ini|alfa;|beta;|gama;|fim", "ini|alfa;|beta;|Extra(1);|gama;|fim", "ini|fim" },
                    new[] { "a origem removeu e o destino acrescentou", "ini|alfa;|beta;|gama;|fim", "ini|fim", "ini|alfa;|beta;|Extra(1);|gama;|fim" },
                    new[] { "remocao parcial", "ini|alfa;|beta;|gama;|fim", "ini|alfa;|gama;|fim", "ini|alfa;|beta;|Extra(1);|gama;|fim" },
                    new[] { "com linha em branco", "ini|alfa;||beta;|fim", "ini||fim", "ini|alfa;||Extra(1);|beta;|fim" }
                };
                foreach (string[] c in casos)
                {
                    var j = Convertida(p, c[1], c[2], c[3]);
                    if (j.Decisoes.Count != 1 || j.Decisoes[0].Sugestao == null) { Conferir("sugestao aceita: " + c[0], j.Decisoes.Count == 0, "sem sugestao"); continue; }
                    var l = j.Linhas.ToList();
                    l.RemoveRange(j.Decisoes[0].Ini, j.Decisoes[0].Fim - j.Decisoes[0].Ini);
                    l.InsertRange(j.Decisoes[0].Ini, j.Decisoes[0].Sugestao);
                    var r = Convertida(p, c[1], c[2], string.Join("|", l));
                    Conferir("sugestao aceita: " + c[0], r.Decisoes.Count == 0 && !r.Mudou && r.Linhas.SequenceEqual(l), r.Decisoes.Count + " conflito(s)");
                }
                Conferir("um apagou e o outro alterou a mesma linha: continua conflito", Convertida(p, "ini|Valor := 1;|fim", "ini|fim", "ini|Valor := 2;|fim").Decisoes.Count == 1, "");
                Conferir("linha apagada na origem que ficou no destino: continua conflito", Convertida(p, "ini|alfa;|beta;|fim", "ini|fim", "ini|alfa;|Extra(1);|fim").Decisoes.Count == 1, "");
            }
            finally { Directory.Delete(p, true); }
        }

        static void AcrescimoNosDoisLados()
        {
            string p = PastaTemp();
            try
            {
                string b = "ini;|um;|fim;", o = "ini;|um;|Origem(1);|Trocar(2);|fim;", d = "ini;|um;|Destino(8);|fim;";
                var c = Convertida(p, b, o, d).Decisoes.Single();
                Conferir("os dois lados so acrescentaram: sugere as duas partes", c.Soma && string.Join("|", c.Sugestao) == "Destino(8);|Origem(1);|Trocar(2);", "");
                foreach (string g in new[] { "ini;|um;|Destino(8);|Origem(1);|Trocar(2);|fim;", "ini;|um;|Origem(1);|Trocar(2);|Destino(8);|fim;", "ini;|um;|Destino(8);||  Origem(1);|Trocar(2);|fim;" })
                {
                    var r = Convertida(p, b, o, g);
                    Conferir("gravado com os dois lados: 0 conflito", r.Decisoes.Count == 0 && !r.Mudou, g);
                }
                foreach (string g in new[] { "ini;|um;|Destino(8);|Origem(1);|fim;", "ini;|um;|Destino(8);|Origem(1);|Trocar(3);|fim;", "ini;|um;|Origem(1);|Destino(8);|Trocar(2);|fim;", "ini;|um;|Trocar(2);|Origem(1);|Destino(8);|fim;" })
                    Conferir("linha da origem faltando, alterada, separada ou fora de ordem: conflito", Convertida(p, b, o, g).Decisoes.Count == 1, g);
                c = Convertida(p, b, o, "ini;|um;|Tela.Trocar(5);|fim;").Decisoes.Single();
                Conferir("linhas parecidas nos dois lados: nao sugere", !c.Soma && c.Sugestao == null && c.Parecidas.Count > 0, "");
                Conferir("so \"end;\" em comum nao conta como incluido", Convertida(p, "a;|fim;", "a;|end;|fim;", "a;|begin|x;|end;|fim;").Decisoes.Count == 1, "");

                // Linhas repetidas em volta: gravar os dois lados, nas duas ordens, precisa zerar; tirar uma linha da origem, nunca pode.
                var rd = new Random(7);
                string[] comuns = { "end;", "begin", "", "x;", "y;" };
                Func<int, List<string>> sorteia = n => Enumerable.Range(0, n).Select(i => comuns[rd.Next(comuns.Length)]).ToList();
                int total = 0, ficou = 0, errado = 0;
                string exemplo = "";
                for (int v = 0; v < 3000; v++)
                {
                    List<string> bb = sorteia(8), oo = sorteia(3), dd = sorteia(3);
                    oo[rd.Next(3)] = "Origem(" + v + ");"; dd[rd.Next(3)] = "Destino(" + v + ");";
                    int em = rd.Next(9);
                    Func<List<string>, string> com = l => string.Join("|", bb.Take(em).Concat(l).Concat(bb.Skip(em)));
                    string sb = string.Join("|", bb), so = com(oo);
                    var j = Convertida(p, sb, so, com(dd));
                    if (j.Decisoes.Count != 1) continue;
                    foreach (var g in new[] { dd.Concat(oo).ToList(), oo.Concat(dd).ToList() })
                    {
                        total++;
                        if (Convertida(p, sb, so, com(g)).Decisoes.Count > 0) { ficou++; if (exemplo.Length == 0) exemplo = sb + " => " + so + " => " + com(g); }
                        // Sem conflito so se a linha que falta entrar sozinha; o que nao pode e ela sumir do resultado.
                        var s = Convertida(p, sb, so, com(g.Where(x => !x.StartsWith("Origem")).ToList()));
                        if (s.Decisoes.Count == 0 && !s.Linhas.Any(x => x.StartsWith("Origem"))) errado++;
                    }
                }
                Conferir("acrescimos aleatorios com linhas repetidas: gravados, somem", ficou == 0, ficou + " de " + total + (exemplo.Length > 0 ? ": " + exemplo : ""));
                Conferir("acrescimos aleatorios sem a linha da origem: ela nunca se perde", errado == 0, errado + " de " + total);
            }
            finally { Directory.Delete(p, true); }
        }

        static void RegraDepoisDoPonto()
        {
            var q = new Dictionary<string, object> { { "de", "Objeto.Metodo" }, { "para", "Objeto.Novo" }, { "tipo", "auto" }, { "onde", "codigo" }, { "literal", true },
                { "linha", "Tela.Objeto.Metodo; MeuObjeto.Metodo; Objeto.Metodos;" } };
            string r = Util.Str(Conversor.Testar(q), "resultado");
            Conferir("regra com ponto casa depois de outro ponto", r == "Tela.Objeto.Novo; MeuObjeto.Metodo; Objeto.Metodos;", r);
            q["de"] = "Metodo"; q["para"] = "Novo"; q["linha"] = "Tela.Metodo;";
            var t = Conversor.Testar(q);
            Conferir("palavra sozinha depois do ponto: nao casa e explica como corrigir", !Util.Bool(t, "aplicou") && Util.Str(t, "motivo").Contains("Tela.Metodo"), Util.Str(t, "motivo"));
            q["linha"] = "x := 1; // Metodo";
            Conferir("explica que o texto esta em comentario", Util.Str(Conversor.Testar(q), "motivo").Contains("comentário"), Util.Str(Conversor.Testar(q), "motivo"));
        }

        static void ArquivoLocal()
        {
            string p = PastaTemp();
            try
            {
                string[] v = { Path.Combine(p, "b"), Path.Combine(p, "o"), Path.Combine(p, "d") };
                for (int i = 0; i < 3; i++)
                {
                    Directory.CreateDirectory(v[i]);
                    File.WriteAllLines(Path.Combine(v[i], i < 2 ? "Velho.dproj.local" : "Novo.dproj.local"), L("a;|b;|c;|d;"));
                }
                File.WriteAllText(Path.Combine(v[2], "Novo.identcache"), "x");
                File.WriteAllText(Path.Combine(v[2], "u.pas"), "x");
                var cfg = new Dictionary<string, object> { { "base", v[0] }, { "origem", v[1] }, { "destino", v[2] }, { "perfil", "delphi" }, { "_pasta", p } };
                var sug = ((System.Collections.IEnumerable)Associado.Sugerir(cfg, p, Inventario(p, v[0], v[1], v[2]).Values.ToList())["sugestoes"]).Cast<object>().Count();
                Conferir("nao sugere associar configuracao local", sug == 0, sug + " sugestao(oes)");
                string n = Util.Str(CopiaDestino.Copiar(v[2], "Copia", "delphi"), "destino");
                string f = string.Join(", ", Directory.GetFiles(n).Select(Path.GetFileName));
                Conferir("nova versao nao leva .local nem .identcache", f == "u.pas", f);
            }
            finally { Directory.Delete(p, true); }
        }

        static string Alertas(string b, string o, string d, bool todos = false)
        {
            return string.Join(" ; ", Adaptacoes.Analisar(new List<RegraConv>(), L(b), L(o), L(d)).Where(x => todos || x.Alerta).Select(x => x.Tipo + " " + string.Join(",", x.Trocas.Select(t => t.Ini + 1))));
        }

        static void AlertasDeAdaptacao()
        {
            string r = Alertas("ini;|Const Pasta = '/a/';|fim;", "ini;|Const Pasta = '/a/';|fim;", "ini;|Const Pasta = '/b/';|fim;");
            Conferir("alerta: valor fixo trocado", r == "valor 2", r);
            r = Alertas("ini;|Tempo := 30;|fim;", "ini;|Tempo := 30;|fim;", "ini;|Tempo := 300;|fim;");
            Conferir("alerta: numero trocado", r == "valor 2", r);
            r = Alertas("ini;|Tempo := 30;|fim;", "ini;|Tempo := 60;|fim;", "ini;|Tempo := 60;|fim;");
            Conferir("mudanca que veio da origem nao e adaptacao", r == "", r);

            string b = "ini;|x.Font.Color := y.Font.Color;|x.Font.Name := y.Font.Name;|fim;";
            var l = Adaptacoes.Analisar(new List<RegraConv>(), L(b), L(b), L("ini;|x.Font.Family := y.Font.Family;|x.Font.Family := y.Font.Family;|fim;"));
            Conferir("alerta: atribuicao repetida, com as linhas da base", l.Count == 1 && l[0].Tipo == "repetida" && string.Join("|", l[0].Base) == "x.Font.Color := y.Font.Color;|x.Font.Name := y.Font.Name;",
                l.Count + " item(ns)");
            l = Adaptacoes.Analisar(new List<RegraConv>(), L("ini;|{$R x}|fim;"), L("ini;|{$R x}|fim;"), L("ini;|a.b := c;|a.b := c;|fim;")).Where(x => x.Alerta).ToList();
            Conferir("repetida sem atribuicao na base nao oferece a base", l.Count == 1 && l[0].Trocas[0].Novas == null, l.Count + " alerta(s)");
            r = Alertas("a := 1;|a := 1;|x;|fim;", "a := 1;|a := 1;|x;|fim;", "a := 1;|a := 1;|y;|a := 1;|a := 1;|fim;");
            Conferir("repeticao que ja existia na base nao alerta", !r.Contains("repetida"), r);

            b = "ini;" + string.Concat(Enumerable.Range(1, 5).Select(n => "|p" + n + "Tela.Alignment := taLeft;|sep" + n + ";")) + "|fim;";
            string d = b.Replace("Alignment := taLeft", "HorzAlign := TAlign.Leading").Replace("p4Tela.HorzAlign := TAlign.Leading", "p4Tela.HorzAlign := TAlign.Center");
            l = Adaptacoes.Analisar(new List<RegraConv>(), L(b), L(b), L(d)).Where(x => x.Alerta).ToList();
            Conferir("alerta: conversao diferente das demais", l.Count == 1 && l[0].Tipo == "diferente" && l[0].Trocas[0].Ini == 7 && l[0].Nota.Contains("TAlign.Leading") && l[0].Nota.Contains("TAlign.Center")
                && l[0].Trocas[0].Novas[0] == "p4Tela.HorzAlign := TAlign.Leading;", l.Count + " alerta(s)");
            string p = PastaTemp();
            try
            {
                File.WriteAllText(Path.Combine(p, "conversao.json"), "{\"regras\":[{\"id\":\"t\",\"nome\":\"T\",\"tipo\":\"auto\",\"onde\":\"codigo\",\"mapa\":{\"taLeft\":\"TAlign.Leading\"}}]}");
                var regras = Conversor.Regras(new Perfil { Pasta = p }, p);
                string b2 = b.Replace("Alignment", "HorzAlign");
                r = string.Join(",", Adaptacoes.Analisar(regras, L(b2), L(b2), L(d)).Select(x => x.Tipo));
                Conferir("conversao que as regras ja fazem conta como maioria", r == "diferente", r);
            }
            finally { Directory.Delete(p, true); }

            b = "ini;|Atualizar(Tela);|meio;|Atualizar(Tela);|Gravar(1);|resto;|fim;";
            r = Alertas(b, b, "ini;|//Atualizar(Tela);|meio;|  // Atualizar( Tela );|Gravar(1);|resto;|fim;");
            Conferir("alerta: codigo comentado, agrupado por instrucao", r == "comentado 2,4", r);
            r = Alertas(b, b, "ini;|Atualizar(Tela);|meio;|Atualizar(Tela);|{|Gravar(1);|}|resto;|fim;");
            Conferir("codigo dentro de comentario de varias linhas", r == "comentado 6", r);
            r = Alertas("ini;|// Atualizar(Tela);|fim;", "ini;|// Atualizar(Tela);|fim;", "ini;|// Atualizar(Tela);|// outro texto|fim;");
            Conferir("comentario que ja era comentario nao alerta", r == "", r);

            b = "ini;|  x.Cor := 1;|fim;";
            Conferir("so espacos: nada a conferir", Alertas(b, b, "ini;|      x.Cor := 1;|fim;", true) == "", "");
            r = Alertas(b, b, "ini;|  x.Fundo := Azul;|fim;", true);
            Conferir("adaptacao comum aparece sem alerta", r == "outro 2", r);
        }

        static string Aprendidas(List<RegraConv> regras, string b, string d)
        {
            return string.Join(" ; ", Sugestoes.Aprender(regras, Sugestoes.Pares(regras, "u.pas", L(b), L(d)), new string[0]).Select(x => x.De + "=" + x.Para + " " + x.Vezes + "/" + x.Total));
        }

        static void SugerirRegras()
        {
            var nada = new List<RegraConv>();
            Func<int, string, string> rep = (n, s) => "ini;" + string.Concat(Enumerable.Range(1, n).Select(i => "|" + s.Replace("#", i.ToString()) + "|sep" + i + ";")) + "|fim;";
            string r = Aprendidas(nada, rep(3, "p#.Cor := Azul#;"), rep(3, "p#.Fundo.Cor := Azul#;"));
            Conferir("troca repetida 3 vezes vira sugestao, so como membro", r == ".Cor=.Fundo.Cor 3/3", r);
            r = Aprendidas(nada, rep(2, "p#.Cor := Azul#;"), rep(2, "p#.Fundo.Cor := Azul#;"));
            Conferir("troca feita 2 vezes nao e sugerida", r == "", r);
            string b = rep(10, "Chamar(#, velho);"), d = b.Replace("velho", "novo");
            r = Aprendidas(nada, b, d.Replace("Chamar(1, novo)", "Chamar(1, velho)"));
            Conferir("9 de 10 iguais: sugere", r == "velho=novo 9/10", r);
            r = Aprendidas(nada, b, d.Replace("Chamar(1, novo)", "Chamar(1, velho)").Replace("Chamar(2, novo)", "Chamar(2, outro)"));
            Conferir("8 de 10 iguais: nao sugere", r == "", r);
            r = Aprendidas(nada, rep(4, "// Chamar(#, velho);"), rep(4, "// Chamar(#, novo);"));
            Conferir("comentario nao ensina regra", r == "", r);
            r = Aprendidas(nada, rep(4, "{$IFDEF VELHO} a#; {$ENDIF}"), rep(4, "{$IFNDEF NOVO} a#; {$ENDIF}"));
            Conferir("diretiva de compilacao nao ensina regra", r == "", r);

            string p = PastaTemp();
            try
            {
                var pf = new Perfil { Pasta = PastaTempVazia(p) };
                Conversor.Criar(pf, p, new Dictionary<string, object> { { "de", ".Cor" }, { "para", ".Fundo.Cor" }, { "literal", true }, { "tipo", "auto" }, { "onde", "codigo" } });
                List<RegraConv> regras = Conversor.Regras(pf, p);
                r = Aprendidas(regras, rep(3, "p#.Cor := Azul#;"), rep(3, "p#.Fundo.Cor := Azul#;"));
                Conferir("o que uma regra ja faz nao e sugerido", r == "", r);
                r = string.Join("|", Conversor.Convertidas(L("x.Cor := 1;|Cor := x.Corpo;|f(1).cor := 2;"), regras));
                Conferir("regra de membro nao muda variavel nem nome maior", r == "x.Fundo.Cor := 1;|Cor := x.Corpo;|f(1).Fundo.Cor := 2;", r);
            }
            finally { Directory.Delete(p, true); }
        }

        static string Tela(string a, string b)
        {
            var r = Telas.Comparar(L(a), L(b));
            return string.Join(" ; ", ((List<Dictionary<string, object>>)r["componentes"]).Select(c => c["situacao"] + " " + c["nome"] + ":" + c["classe"] + " " +
                string.Join(", ", ((List<Dictionary<string, object>>)c["props"]).Select(p => p["nome"] + " " + (p["antes"] ?? "-") + ">" + (p["depois"] ?? "-"))))) + ((bool)r["ordem"] ? " ; ordem" : "");
        }

        static void MudancasDaTela()
        {
            Func<string, string> t = s => "object frmX: TfrmX|  Left = 1|  OnClick = FormClick|" + s + "end|";
            string bt = "  object btOk: TButton|    Caption = 'Ok'|    Width = 75|  end|", pn = "  object pn: TPanel|    Height = 20|  end|";
            string r = Tela(t(bt), t(bt).Replace("Left = 1", "Left = 9").Replace("|  OnClick = FormClick", "").Replace("Width = 75", "Width = 75|    Enabled = False"));
            Conferir("tela: propriedade mudada, tirada e acrescentada", r == "mudou frmX:TfrmX Left 1>9, OnClick FormClick>- ; mudou btOk:TButton Enabled ->False", r);
            r = Tela(t(bt), t(pn));
            Conferir("tela: componente novo e removido", r == "novo pn:TPanel Height ->20 ; removido btOk:TButton Caption 'Ok'>-, Width 75>-", r);
            r = Tela(t(bt + pn), t(pn.Replace("  end|", bt + "  end|")).Replace("btOk: TButton", "btOk: TBitBtn"));
            Conferir("tela: componente que foi para dentro de outro e trocou de classe", r == "mudou btOk:TBitBtn (classe) TButton>TBitBtn, (dentro de) frmX>pn ; ordem", r);
            r = Tela(t(bt + pn), t(pn + bt));
            Conferir("tela: so a ordem mudou", r == " ; ordem", r);
            r = Tela(t(bt), t(bt.Replace("    ", "  ").Replace("'Ok'", "|      'O' +|      'k'")));
            Conferir("tela: recuo e quebra do texto nao sao mudanca", r == "", r);
            r = Tela(t("  Caption = 'Descri'#231#227'o'|"), t("  Caption = 'Descri'#231#227'o'#13'It''s'|"));
            Conferir("tela: texto com acento aparece legivel", r == "mudou frmX:TfrmX Caption 'Descrição'>'Descrição'#13'It''s'", r);
            string col = "  Cols = <|    item|      Title = 'A'|      Sub = <|        item|          N = 1|        end>|    end|    item|      Title = 'end>'|    end>|  Lst.Strings = (|    'um)'|    'dois')|  Bmp.Data = {|    0A0B|    0C}|";
            r = Tela(t(col), t(col.Replace("N = 1", "N = 2").Replace("'dois'", "'tres'").Replace("0C}", "0D}")));
            Conferir("tela: colecao, lista e dados binarios", r == "mudou frmX:TfrmX Cols[0].Sub[0].N 1>2, Lst.Strings 'um)'\n'dois'>'um)'\n'tres', Bmp.Data (dados: 3 bytes)>(dados: 3 bytes), conteúdo diferente", r);
            string fr = "  object f1: TFr|    object ed: TEdit|      Top = 1|    end|  end|  object f2: TFr|    object ed: TEdit|      Top = 1|    end|  end|";
            r = Tela(t(fr), t(fr.Replace("f2: TFr|    object ed: TEdit|      Top = 1", "f2: TFr|    object ed: TEdit|      Top = 5")));
            Conferir("tela: nome repetido em outro frame", r == "mudou ed:TEdit Top 1>5", r);
            Conferir("tela: formato desconhecido avisa", Erro(() => Tela("texto qualquer", t(bt))).Contains("formato texto") && Erro(() => Tela(t(bt), t("  ???|"))).Contains("linha 4")
                && Erro(() => Tela(t(bt), "object a: TA|  Left = 1")).Length > 0, "");
        }

        static void SugestoesNoProjeto()
        {
            string p = PastaTemp();
            try
            {
                string[] v = { Path.Combine(p, "b"), Path.Combine(p, "o"), Path.Combine(p, "d") };
                foreach (string x in v) Directory.CreateDirectory(x);
                // A origem mudou so o numero e o destino, so o nome: sem a regra, conflito em cada arquivo.
                string a = "ini;|p1.Tom := 1;|s1;|p2.Tom := 2;|s2;|p3.Tom := 3;|s3;|p4.Tom := 4;|fim;", dA = a.Replace(".Tom", ".Cor");
                string[] conteudo = { a, a.Replace(":= 4", ":= 5"), dA };
                for (int i = 0; i < 3; i++) for (int n = 0; n < 40; n++) File.WriteAllLines(Path.Combine(v[i], "u" + n + ".pas"), L(conteudo[i]));
                var cfg = new Dictionary<string, object> { { "base", v[0] }, { "origem", v[1] }, { "destino", v[2] }, { "perfil", "delphi" } };
                List<string> l = Enumerable.Range(0, 40).Select(n => "u" + n + ".pas").ToList();
                var sg = (List<Dictionary<string, object>>)Sugestoes.Sugerir(cfg, p, l)["sugestoes"];
                Conferir("sugestao soma os arquivos do projeto", sg.Count == 1 && Util.Str(sg[0], "de") == ".Tom" && Util.Str(sg[0], "vezes") == "160" && Util.Str(sg[0], "arquivos") == "40"
                    && Util.Str(sg[0], "antes") == "p1.Tom := 1;" && Util.Str(sg[0], "depois") == "p1.Cor := 1;", sg.Count + " sugestao(oes)");
                var s = Sugestoes.Simular(cfg, p, l, sg);
                Conferir("simular mostra os conflitos com e sem as regras", Util.Str(s, "antes") == "40" && Util.Str(s, "depois") == "0", s["antes"] + " => " + s["depois"]);
                Conferir("sugerir e simular nao criam regra", !File.Exists(Path.Combine(p, "conversao.json")), "");
                Conferir("criar sem marcar nada e recusado", Erro(() => Sugestoes.Criar(cfg, p, new List<Dictionary<string, object>>())).Length > 0 && !File.Exists(Path.Combine(p, "conversao.json")), "");
                Sugestoes.Criar(cfg, p, sg);
                Conferir("regra criada: a troca sai das sugestoes", ((List<Dictionary<string, object>>)Sugestoes.Sugerir(cfg, p, l)["sugestoes"]).Count == 0, "");
                s = Sugestoes.Simular(cfg, p, l, new List<Dictionary<string, object>> { new Dictionary<string, object> { { "de", "naoExiste" }, { "para", "nada" } } });
                Conferir("depois de criar, os conflitos sao os que a simulacao mostrou", Util.Str(s, "antes") == "0", s["antes"].ToString());
                Conversor.Mudar(Perfil.Por(Perfil.Carregar(), "delphi"), p, "tom", "desligar", null);
                Conferir("regra desligada nao volta como sugestao", ((List<Dictionary<string, object>>)Sugestoes.Sugerir(cfg, p, l)["sugestoes"]).Count == 0, "");
            }
            finally { Directory.Delete(p, true); }
        }

        static void AdaptacaoConferida()
        {
            string p = PastaTemp();
            try
            {
                string[] v = { Path.Combine(p, "b"), Path.Combine(p, "o"), Path.Combine(p, "d") };
                foreach (string x in v) Directory.CreateDirectory(x);
                Action<string> grava = s => File.WriteAllLines(Path.Combine(v[2], "u.pas"), L(s));
                for (int i = 0; i < 2; i++) File.WriteAllLines(Path.Combine(v[i], "u.pas"), L("ini;|  Pasta := '/a/';|fim;"));
                grava("ini;|    Pasta := '/b/';|fim;");
                var cfg = new Dictionary<string, object> { { "base", v[0] }, { "origem", v[1] }, { "destino", v[2] }, { "perfil", "delphi" } };
                Func<Dictionary<string, object>> ve = () => Adaptacoes.Listar(cfg, p, new[] { "u.pas" }, false).SingleOrDefault() ?? new Dictionary<string, object> { { "pendentes", 0 } };
                Func<string> chave = () => Util.Str(((List<Dictionary<string, object>>)ve()["itens"])[0], "chave");
                Conferir("alerta comeca pendente", Util.Str(ve(), "pendentes") == "1", "");
                Adaptacoes.Marcar(p, "u.pas", new[] { chave() }, true);
                Conferir("conferido deixa de ser pendente", Util.Str(ve(), "pendentes") == "0" && Util.Str(ve(), "alertas") == "1", "");
                grava("nova;|outra;|ini;|    Pasta := '/b/';|fim;");
                Conferir("linha que so mudou de lugar continua conferida", Util.Str(ve(), "pendentes") == "0", "");
                grava("ini;|    Pasta := '/c/';|fim;");
                Conferir("destino mudou a linha: volta a pendente", Util.Str(ve(), "pendentes") == "1", "");
                var inv = Inventario(p, v[0], v[1], v[2]);
                var r = Merge.SemPainel(cfg, p, inv.Values.ToList(), false);
                Conferir("merge sem painel lista os alertas, sem contar como pendencia", ((List<object>)r["alertas"]).Count == 1 && ((List<object>)r["pendentes"]).Count == 0
                    && !Motor.ExigeAcao(inv["u.pas"]["Classe"]), inv["u.pas"]["Classe"]);
                string bk = Util.Str(Adaptacoes.UsarBase(cfg, p, "u.pas", chave()), "backup");
                Conferir("usar a base grava com backup e no recuo do destino", File.ReadAllLines(Path.Combine(v[2], "u.pas"))[1] == "    Pasta := '/a/';" && File.Exists(bk) && Util.Str(ve(), "pendentes") == "0", "");
            }
            finally { Directory.Delete(p, true); }
        }

        // --merge logo depois de --inventario, em projeto que o painel nunca gerou.
        static void LinhaDeComando()
        {
            string p = PastaTemp(), antes = App.PastaProjetos;
            try
            {
                App.PastaProjetos = Path.Combine(p, "projetos");
                string[] v = { Path.Combine(p, "b"), Path.Combine(p, "o"), Path.Combine(p, "d") };
                for (int i = 0; i < 3; i++)
                {
                    Directory.CreateDirectory(v[i]);
                    File.WriteAllLines(Path.Combine(v[i], "u.pas"), L(new[] { "a;|b;|c;|d;", "a;|b;|c;|d2;", "a2;|b;|c;|d;" }[i]));
                }
                App.Inventariar(new[] { "--inventario", "novo", v[0], v[1], v[2] });
                string erro = Erro(() =>
                {
                    var cfg = Servidor.ConfigProjeto("novo");
                    string pasta = Util.Str(cfg, "_pasta");
                    Merge.SemPainel(cfg, pasta, Util.LerCsv(Relatorio.ArqCsv(pasta, Servidor.UltimoRelatorio(pasta))), true);
                });
                Conferir("--merge funciona depois de --inventario", erro.Length == 0 && File.ReadAllLines(Path.Combine(v[2], "u.pas")).SequenceEqual(L("a2;|b;|c;|d2;")), erro);
                string arq = Path.Combine(App.PastaProjetos, "novo", "projeto.json");
                var pj = Util.LerJsonArquivo(arq);
                pj["excluir"] = new List<string> { "meu*" }; pj["travarOrigem"] = true;
                Util.GravarJson(arq, pj);
                App.Inventariar(new[] { "--inventario", "novo", v[0], v[1], v[2] });
                pj = Util.LerJsonArquivo(arq);
                Conferir("--inventario mantem a configuracao do projeto que ja existe", string.Join("", Util.Lista(pj, "excluir")) == "meu*" && Util.Bool(pj, "travarOrigem"), "");
                Conferir("--inventario com pasta errada nao cria projeto", Erro(() => App.Inventariar(new[] { "--inventario", "x", v[0], v[1], p + "\\nada" })).Length > 0
                    && !Directory.Exists(Path.Combine(App.PastaProjetos, "x")), "");
            }
            finally { App.PastaProjetos = antes; Directory.Delete(p, true); }
        }

        static void LinhasParecidas()
        {
            string p = PastaTemp();
            try
            {
                Decisao c = Convertida(p, "ini|a := 1;|fim", "ini|Gravar(Arquivo, 1);|begin|fim", "ini|Tela.Gravar(Arquivo, 1);|begin|fim").Decisoes.Single();
                Conferir("avisa a mesma chamada, uma delas adaptada", c.Parecidas.Count == 1 && c.Parecidas[0][0] == "Tela.Gravar(Arquivo, 1);", c.Parecidas.Count + "");
                c = Convertida(p, "ini|a := 1;|fim", "ini|Gravar(Arquivo);|fim", "ini|Imprimir(Relatorio);|fim").Decisoes.Single();
                Conferir("chamadas diferentes: sem aviso", c.Parecidas.Count == 0, c.Parecidas.Count + "");
            }
            finally { Directory.Delete(p, true); }
        }

        // Regras gerais (perfil) mudadas so no projeto: o arquivo do perfil nunca e alterado.
        static void RegrasDoProjeto()
        {
            string p = PastaTemp(), pr = PastaTemp();
            try
            {
                string arq = Path.Combine(p, "conversao.json"), json = "{\"regras\":[{\"id\":\"g1\",\"nome\":\"G1\",\"tipo\":\"auto\",\"onde\":\"codigo\",\"de\":\"\\\\bUm\\\\b\",\"para\":\"Dois\"}," +
                    "{\"id\":\"g2\",\"nome\":\"G2\",\"tipo\":\"auto\",\"onde\":\"uses\",\"mapa\":{\"UA\":\"UB\"}}]}";
                File.WriteAllText(arq, json);
                var pf = new Perfil { Pasta = p };
                Func<string> vale = () => string.Join(",", Conversor.Regras(pf, pr).Select(x => x.Id));
                Func<string, string, string> campo = (id, k) => Util.Str(Conversor.Listar(pf, pr).Single(x => Util.Str(x, "id") == id), k);
                Conversor.Mudar(pf, pr, "g1", "desligar", null);
                Conferir("desligar uma regra geral vale no projeto", vale() == "g2" && campo("g1", "ativa") == "False", vale());
                Conversor.Mudar(pf, pr, "g1", "ligar", null);
                Conferir("ligar de novo volta ao que era", vale() == "g1,g2" && campo("g1", "alterada") == "False", vale());
                var q = new Dictionary<string, object> { { "nome", "Minha" }, { "de", "Um" }, { "para", "Tres" }, { "literal", true }, { "tipo", "auto" }, { "onde", "codigo" } };
                Conversor.Mudar(pf, pr, "g1", "gravar", q);
                Conferir("editar uma regra geral mantem a ordem e o texto digitado", vale() == "g1,g2" && Conversor.Regras(pf, pr)[0].Para == "Tres" && campo("g1", "de") == "Um"
                    && campo("g1", "alterada") == "True", vale());
                Conversor.Mudar(pf, pr, "g1", "desligar", null);
                Conversor.Mudar(pf, pr, "g1", "gravar", q);
                Conferir("editar regra desligada nao a liga", vale() == "g2", vale());
                Conversor.Mudar(pf, pr, "g1", "restaurar", null);
                Conferir("restaurar volta a regra geral", Conversor.Regras(pf, pr)[0].Para == "Dois", "");
                Conversor.Mudar(pf, pr, "g2", "excluir", null);
                Conferir("excluir uma regra geral a tira so do projeto", vale() == "g1" && campo("g2", "excluida") == "True" && Conversor.Regras(pf, PastaTempVazia(p)).Count == 2, vale());
                Conversor.Criar(pf, pr, q);
                Conversor.Mudar(pf, pr, "minha", "desligar", null);
                Conferir("regra do projeto desligada continua na lista", vale() == "g1" && campo("minha", "ativa") == "False" && campo("minha", "tipo") == "auto", vale());
                Conversor.Mudar(pf, pr, "minha", "excluir", null);
                Conferir("regra do projeto excluida sai da lista", Conversor.Listar(pf, pr).Count == 2, "");
                q["de"] = "("; q["literal"] = false;
                Conferir("editar com expressao invalida nao grava", Erro(() => Conversor.Mudar(pf, pr, "g1", "gravar", q)).Length > 0 && Conversor.Regras(pf, pr)[0].Para == "Dois", "");
                Conferir("o arquivo do perfil nao muda", File.ReadAllText(arq) == json, "");
            }
            finally { Directory.Delete(p, true); Directory.Delete(pr, true); }
        }

        static string PastaTempVazia(string p) { string v = Path.Combine(p, "vazia"); Directory.CreateDirectory(v); return v; }

        static void PastaAppRecriada()
        {
            string p = PastaTemp();
            try
            {
                Func<string, string, KeyValuePair<string, byte[]>> a = (n, t) => new KeyValuePair<string, byte[]>(n, System.Text.Encoding.UTF8.GetBytes(t));
                string web = "app\\web\\index.html", perfil = "app\\perfis\\x\\perfil.json";
                Embutidos.Extrair(p, new[] { a(web, "v1"), a(perfil, "v1") });
                Conferir("pasta app e criada a partir do executavel", File.ReadAllText(Path.Combine(p, web)) == "v1", "");
                File.WriteAllText(Path.Combine(p, perfil), "meu");
                Embutidos.Extrair(p, new[] { a(web, "v2"), a(perfil, "v2") });
                Conferir("arquivo nao alterado e atualizado pela versao nova", File.ReadAllText(Path.Combine(p, web)) == "v2", "");
                Conferir("arquivo alterado pelo usuario fica como esta", File.ReadAllText(Path.Combine(p, perfil)) == "meu", "");
            }
            finally { Directory.Delete(p, true); }
        }

        static void CicloDoMerge()
        {
            string p = PastaTemp();
            try
            {
                string[] v = { Path.Combine(p, "b"), Path.Combine(p, "o"), Path.Combine(p, "d") };
                foreach (string x in v) Directory.CreateDirectory(x);
                for (int i = 0; i < 3; i++) File.WriteAllLines(Path.Combine(v[i], "u.pas"), L(new[] { "a;|valor := 1;|c;", "a;|valor := 2;|c;|chamadaNova(1);", "a;|valor := 3;|c;" }[i]));
                File.WriteAllLines(Path.Combine(v[1], "nova.pas"), L("unit nova;|end."));
                File.WriteAllBytes(Path.Combine(v[1], "som.dll"), new byte[] { 1, 0, 2 });
                var cfg = new Dictionary<string, object> { { "nome", "t" }, { "base", v[0] }, { "origem", v[1] }, { "destino", v[2] }, { "perfil", "delphi" }, { "modo", "versoes" } };
                Util.GravarJson(Path.Combine(p, "projeto.json"), cfg);

                var novos = Merge.Previa(cfg, p, new[] { "nova.pas", "som.dll" });
                Merge.Aplicar(cfg, p, novos.Select(x => new KeyValuePair<string, string>(Util.Str(x, "arquivo"), Util.Str(x, "hash"))));
                Conferir("copia arquivo novo e binario para o destino", File.Exists(Path.Combine(v[2], "nova.pas")) && File.ReadAllBytes(Path.Combine(v[2], "som.dll")).Length == 3, "");
                var falta = Merge.Conferir(cfg, p, new[] { "u.pas" });
                Conferir("conferencia acha linha da origem que falta", falta.Any(x => Util.Str(x, "tipo") == "ausente" && Util.Str(x, "total") == "2"), falta.Count + " achado(s)");

                Conferir("antes de resolver exige acao", Inventario(p, v[0], v[1], v[2])["u.pas"]["Classe"] == "D-conflito", "");
                Conferir("nao conclui com pendencia", Erro(() => Merge.Concluir(p)).Contains("1 arquivo"), "");
                Resolvidos.Marcar(cfg, p, new[] { "u.pas" }, true);
                Conferir("resolvido sai do que exige acao", Inventario(p, v[0], v[1], v[2])["u.pas"]["Classe"] == "A-resolvido", "");
                File.AppendAllText(Path.Combine(v[2], "u.pas"), "d;");
                Conferir("destino mudou: volta a pendente", Inventario(p, v[0], v[1], v[2])["u.pas"]["Classe"] == "D-conflito", "");
                Resolvidos.Marcar(cfg, p, new[] { "u.pas" }, true);
                Inventario(p, v[0], v[1], v[2]);
                string erro = Erro(() => Merge.Concluir(p));
                var pj = Util.LerJsonArquivo(Path.Combine(p, "projeto.json"));
                Conferir("concluir: a base passa a ser a origem", erro.Length == 0 && Util.Str(pj, "base") == v[1], erro);
                Conferir("depois de concluir, zero pendencia", Inventario(p, v[1], v[1], v[2]).Values.All(x => !Motor.ExigeAcao(x["Classe"])), "");
            }
            finally { Directory.Delete(p, true); }
        }

        static void Renomeado()
        {
            string p = PastaTemp();
            try
            {
                string[] v = { Path.Combine(p, "b"), Path.Combine(p, "o"), Path.Combine(p, "d") }, nome = { "velho.pas", "novo.pas", "velho.pas" };
                for (int i = 0; i < 3; i++)
                {
                    Directory.CreateDirectory(v[i]);
                    File.WriteAllLines(Path.Combine(v[i], nome[i]), L(new[] { "a;|b;|c;|d;", "a;|b;|c;|d2;", "a2;|b;|c;|d;" }[i]));
                }
                var cfg = new Dictionary<string, object> { { "base", v[0] }, { "origem", v[1] }, { "destino", v[2] }, { "perfil", "delphi" }, { "_pasta", p } };
                Conferir("renomeado, sem associar: removido e novo", Inventario(p, v[0], v[1], v[2]).Count == 2, "");
                var csv = Util.LerCsv(Directory.GetFiles(Path.Combine(p, "resultados"), "*.csv")[0]);
                var sug = ((System.Collections.IEnumerable)Associado.Sugerir(cfg, p, csv)["sugestoes"]).Cast<Dictionary<string, object>>().ToList();
                Conferir("sugere o par renomeado", sug.Count == 1 && Util.Str(sug[0], "origem") == "novo.pas" && Util.Str(sug[0], "destino") == "velho.pas", "");
                Associado.Trocar(cfg, p, sug);
                for (int i = 0; i < 3; i++)
                    File.WriteAllLines(Path.Combine(v[i], i == 2 ? "Novo.dpr" : "Velho.dpr"), L(i < 2 ? "program Velho;|uses|  Forms,|  u1 in 'u1.pas';|begin|  Inicio;|end."
                        : "program Novo;|uses|  FMX.Forms,|  U1 in 'u1.pas';|x1;|x2;|x3;|x4;|x5;|x6;|x7;|x8;|begin|  Inicio;|end."));
                var csv2 = Inventario(p, v[0], v[1], v[2]).Values.ToList();
                sug = ((System.Collections.IEnumerable)Associado.Sugerir(cfg, p, csv2)["sugestoes"]).Cast<Dictionary<string, object>>().ToList();
                Conferir("sugere o arquivo de projeto renomeado no destino", sug.Count == 1 && Util.Str(sug[0], "destino") == "Novo.dpr", sug.Count + "");
                foreach (string x0 in new[] { "Velho.dpr", "Novo.dpr" }) foreach (string y in v) File.Delete(Path.Combine(y, x0));
                Associado.Gravar(p, new List<Associado> { new Associado { Rel = nome } });
                var inv = Inventario(p, v[0], v[1], v[2]);
                Conferir("associado vira um item so", inv.Count == 1 && inv["velho.pas"]["Classe"] == "C-merge-automatico", "");
                var x = Merge.Previa(cfg, p, new[] { "velho.pas" })[0];
                Merge.Aplicar(cfg, p, new[] { new KeyValuePair<string, string>("velho.pas", Util.Str(x, "hash")) });
                Conferir("merge do associado grava com o nome do destino", File.ReadAllLines(Path.Combine(v[2], "velho.pas")).SequenceEqual(L("a2;|b;|c;|d2;")), "");
            }
            finally { Directory.Delete(p, true); }
        }

        static void RegraNova()
        {
            string p = PastaTemp();
            try
            {
                var q = new Dictionary<string, object> { { "nome", "Cor Fixa" }, { "de", "Tela.Cor" }, { "para", "Tela.Fundo$" }, { "tipo", "auto" }, { "onde", "codigo" }, { "literal", true },
                    { "motivo", "" }, { "linha", "Tela.Cor := 1; MinhaTela.Cor := 2; // Tela.Cor" } };
                string r = Util.Str(Conversor.Testar(q), "resultado");
                Conferir("regra literal troca a palavra inteira, so no codigo", r == "Tela.Fundo$ := 1; MinhaTela.Cor := 2; // Tela.Cor", r);
                Conversor.Criar(new Perfil { Pasta = p }, p, q);
                Conversor.Criar(new Perfil { Pasta = p }, p, q);
                var l = Conversor.Regras(new Perfil { Pasta = p }, p);
                Conferir("regra criada fica no projeto, com id proprio", l.Count == 2 && l[0].Id == "cor-fixa" && l[1].Id == "cor-fixa-2", "");
                q["de"] = "("; q["literal"] = false;
                Conferir("expressao invalida e recusada", Erro(() => Conversor.Criar(new Perfil { Pasta = p }, p, q)).Length > 0 && Conversor.Regras(new Perfil { Pasta = p }, p).Count == 2, "");
            }
            finally { Directory.Delete(p, true); }
        }

        static void SemPainel()
        {
            string p = PastaTemp();
            try
            {
                string[] v = { Path.Combine(p, "b"), Path.Combine(p, "o"), Path.Combine(p, "d") };
                for (int i = 0; i < 3; i++)
                {
                    Directory.CreateDirectory(v[i]);
                    File.WriteAllLines(Path.Combine(v[i], "livre.pas"), L(new[] { "a;|b;|c;|d;", "a;|b;|c;|d2;", "a2;|b;|c;|d;" }[i]));
                    File.WriteAllLines(Path.Combine(v[i], "duvida.pas"), L(new[] { "a;|b;|c;", "a;|b1;|c;", "a;|b2;|c;" }[i]));
                }
                var cfg = new Dictionary<string, object> { { "base", v[0] }, { "origem", v[1] }, { "destino", v[2] }, { "perfil", "delphi" }, { "modo", "versoes" } };
                var inv = Inventario(p, v[0], v[1], v[2]).Values.ToList();
                var r = Merge.SemPainel(cfg, p, inv, false);
                Conferir("merge sem painel: sem --gravar so informa", ((List<string>)r["prontos"]).Single() == "livre.pas" && File.ReadAllLines(Path.Combine(v[2], "livre.pas"))[3] == "d;", "");
                r = Merge.SemPainel(cfg, p, inv, true);
                var pend = (Dictionary<string, object>)((List<object>)r["pendentes"]).Single();
                Conferir("merge sem painel: grava o livre e devolve a decisao", File.ReadAllLines(Path.Combine(v[2], "livre.pas"))[3] == "d2;" && Util.Str(pend, "arquivo") == "duvida.pas"
                    && Util.Str(((List<Dictionary<string, object>>)pend["decisoes"])[0], "linha") == "2", "");
            }
            finally { Directory.Delete(p, true); }
        }

        static void NovaVersao()
        {
            string p = PastaTemp();
            try
            {
                string d = Path.Combine(p, "2020-01-02_0304 - Sistema"), rel = Path.Combine(d, "Win32", "Release");
                Directory.CreateDirectory(rel);
                Directory.CreateDirectory(Path.Combine(d, "__history"));
                Directory.CreateDirectory(Path.Combine(d, "Win64", "Debug"));
                File.WriteAllText(Path.Combine(d, "a.pas"), "a");
                File.WriteAllText(Path.Combine(d, "a.res"), "r");
                File.WriteAllText(Path.Combine(d, "__history", "a.pas"), "h");
                File.WriteAllText(Path.Combine(rel, "a.dcu"), "x");
                File.WriteAllText(Path.Combine(rel, "lib.dll"), "x");
                File.WriteAllText(Path.Combine(d, "Win64", "Debug", "a.exe"), "x");
                Conferir("nova versao sugere o nome sem a data", Util.Str(CopiaDestino.Info(d), "nome") == "Sistema", "");
                string n = Util.Str(CopiaDestino.Copiar(d, "Sistema", "delphi"), "destino");
                Conferir("nova versao copia os fontes e as DLLs, sem o que foi compilado", File.Exists(Path.Combine(n, "a.res")) && File.Exists(Path.Combine(n, "Win32", "Release", "lib.dll"))
                    && !File.Exists(Path.Combine(n, "Win32", "Release", "a.dcu")) && !Directory.Exists(Path.Combine(n, "Win64")) && !Directory.Exists(Path.Combine(n, "__history")), n.Substring(p.Length));
                Conferir("nova versao nao usa pasta que ja existe", Erro(() => { CopiaDestino.Copiar(d, "Sistema", "delphi"); CopiaDestino.Copiar(d, "Sistema", "delphi"); }).Contains("Já existe"), "");
                Conferir("a pasta copiada fica como estava", Directory.GetFiles(d, "*", SearchOption.AllDirectories).Length == 6, "");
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
