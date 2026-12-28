// Take3 - o que mudou em uma tela (.dfm, .xfm, .fmx em texto) entre a base e a origem, por componente. So leitura. Criado por Takeo.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    internal static class Telas
    {
        sealed class Valor
        {
            /// <summary>Cru: o conteudo inteiro, para comparar. Texto: como aparece na tela.</summary>
            public string Cru, Texto;
        }

        sealed class Componente
        {
            public string Nome = "", Classe = "", Caminho = "", Pai = "";
            public List<KeyValuePair<string, Valor>> Props = new List<KeyValuePair<string, Valor>>();
        }

        static readonly Regex Abre = new Regex(@"^(?:object|inherited|inline)\s+(?:([^\s:]+)\s*:\s*)?([^\s:\[]+)(?:\s*\[\d+\])?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex Propriedade = new Regex(@"^([\w.]+)\s*=\s*(.*)$", RegexOptions.Compiled);
        static readonly Regex Codigo = new Regex(@"'((?:[^']|'')*)'|#(\d+)|\s*\+\s*", RegexOptions.Compiled);

        /// <summary>Componentes na ordem do arquivo. Linha que nao segue o formato gera erro: melhor avisar do que esconder uma mudanca.</summary>
        static List<Componente> Ler(string[] ls)
        {
            var r = new List<Componente>();
            var pilha = new Stack<Componente>();
            for (int i = 0; i < ls.Length; i++)
            {
                string s = ls[i].Trim();
                if (s.Length == 0) continue;
                Match m = Abre.Match(s);
                if (m.Success)
                {
                    Componente pai = pilha.Count > 0 ? pilha.Peek() : null;
                    var c = new Componente { Nome = m.Groups[1].Value, Classe = m.Groups[2].Value, Pai = pai == null ? "" : pai.Nome.Length > 0 ? pai.Nome : pai.Classe };
                    string id = c.Nome;
                    if (id.Length == 0) id = c.Classe + "#" + (r.Count(x => x.Nome.Length == 0 && x.Classe == c.Classe && x.Pai == c.Pai) + 1);
                    c.Caminho = (pai == null ? "" : pai.Caminho + "/") + id;
                    r.Add(c);
                    pilha.Push(c);
                    continue;
                }
                if (s.Equals("end", StringComparison.OrdinalIgnoreCase) && pilha.Count > 0) { pilha.Pop(); continue; }
                if (pilha.Count == 0 || !Ler(ls, ref i, "", pilha.Peek().Props))
                    throw new Exception(r.Count == 0 ? "A tela não está no formato texto." : "A linha " + (i + 1) + " da tela não foi reconhecida: " + s);
            }
            if (pilha.Count > 0) throw new Exception("A tela termina antes de fechar \"" + pilha.Peek().Nome + "\".");
            if (r.Count == 0) throw new Exception("A tela está vazia.");
            return r;
        }

        /// <summary>Le "Nome = valor" a partir da linha i, que avanca ate a ultima linha do valor. Colecoes viram Nome[0].Propriedade.</summary>
        static bool Ler(string[] ls, ref int i, string prefixo, List<KeyValuePair<string, Valor>> props)
        {
            Match m = Propriedade.Match(ls[i].Trim());
            if (!m.Success) return false;
            string nome = prefixo + m.Groups[1].Value, v = m.Groups[2].Value;
            Action<string, string> por = (cru, texto) => props.Add(new KeyValuePair<string, Valor>(nome, new Valor { Cru = cru, Texto = texto }));
            if (v == "<")
            {
                int n = 0, pos = props.Count;
                for (bool fim = false; !fim;)
                {
                    if (++i >= ls.Length || !ls[i].Trim().StartsWith("item", StringComparison.OrdinalIgnoreCase)) return false;
                    for (i++; ; i++)
                    {
                        if (i >= ls.Length) return false;
                        string s = ls[i].Trim();
                        if (s.Length == 0) continue;
                        if (s.Equals("end", StringComparison.OrdinalIgnoreCase)) break;
                        if (s.Equals("end>", StringComparison.OrdinalIgnoreCase)) { fim = true; break; }
                        if (!Ler(ls, ref i, nome + "[" + n + "].", props)) return false;
                    }
                    n++;
                }
                string itens = n + (n == 1 ? " item" : " itens");
                props.Insert(pos, new KeyValuePair<string, Valor>(nome, new Valor { Cru = itens, Texto = itens }));
                return true;
            }
            if (v == "<>") { por(v, "0 itens"); return true; }
            if (v.StartsWith("(") || v.StartsWith("{"))
            {
                string fecha = v[0] == '(' ? ")" : "}";
                var l = new List<string> { v.Substring(1).Trim() };
                while (!l[l.Count - 1].EndsWith(fecha)) { if (++i >= ls.Length) return false; l.Add(ls[i].Trim()); }
                l[l.Count - 1] = l[l.Count - 1].Substring(0, l[l.Count - 1].Length - 1).Trim();
                l.RemoveAll(x => x.Length == 0);
                if (fecha == "}") { string hex = string.Concat(l); por(hex, "(dados: " + hex.Length / 2 + " bytes)"); }
                else por(string.Join("\n", l.Select(Texto)), string.Join("\n", l.Select(Texto)));
                return true;
            }
            while (v.Length == 0 || v.EndsWith("+") || v[0] == '[' && !v.EndsWith("]")) { if (++i >= ls.Length) return false; v = (v + " " + ls[i].Trim()).Trim(); }
            v = Texto(v);
            por(v, v);
            return true;
        }

        /// <summary>Junta os pedacos de um texto ('Descri'#231#227'o' vira 'Descricao' com acentos). Codigos de controle, como #13, ficam a vista.</summary>
        static string Texto(string v)
        {
            if (v.Length == 0 || v[0] != '\'' && v[0] != '#') return v;
            var sb = new StringBuilder();
            bool aberto = false;
            Action<bool> aspas = x => { if (x != aberto) { sb.Append('\''); aberto = x; } };
            int p = 0;
            foreach (Match m in Codigo.Matches(v))
            {
                if (m.Index != p) return v;
                p += m.Length;
                if (m.Value[0] == '\'') { if (m.Groups[1].Length > 0 || v == "''") { aspas(true); sb.Append(m.Groups[1].Value); } }
                else if (m.Value[0] == '#')
                {
                    int n;
                    if (!int.TryParse(m.Groups[2].Value, out n) || n > 0xFFFF) return v;
                    aspas(n >= 32);
                    sb.Append(n < 32 ? "#" + n : n == '\'' ? "''" : ((char)n).ToString());
                }
            }
            aspas(false);
            return p == v.Length ? sb.ToString() : v;
        }

        /// <summary>
        /// Compara duas versoes da tela. Cada componente traz a situacao (mudou, novo ou removido) e as propriedades com o antes e o depois. O nome
        /// identifica o componente, mesmo que ele tenha ido para dentro de outro.
        /// </summary>
        public static Dictionary<string, object> Comparar(string[] antes, string[] depois)
        {
            List<Componente> a = Ler(antes), b = Ler(depois);
            // Nome repetido (dentro de frames, por exemplo): vale o caminho.
            var repetidos = new HashSet<string>(new[] { a, b }.SelectMany(l => l.GroupBy(x => x.Nome, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key)),
                StringComparer.OrdinalIgnoreCase) { "" };
            // A tela em si e uma so: se mudou de nome, continua sendo ela.
            Func<List<Componente>, Componente, string> chave = (l, x) => x == l[0] ? "/" : repetidos.Contains(x.Nome) ? x.Caminho : x.Nome;
            Dictionary<string, Componente> da = a.ToDictionary(x => chave(a, x), StringComparer.OrdinalIgnoreCase), db = b.ToDictionary(x => chave(b, x), StringComparer.OrdinalIgnoreCase);
            var r = new List<Dictionary<string, object>>();
            Action<Componente, string, List<Dictionary<string, object>>> por = (x, situacao, props) => r.Add(new Dictionary<string, object>
                { { "nome", x.Nome }, { "classe", x.Classe }, { "pai", x.Pai }, { "situacao", situacao }, { "props", props } });
            foreach (Componente y in b)
            {
                Componente x;
                if (!da.TryGetValue(chave(b, y), out x)) { por(y, "novo", y.Props.Select(p => Prop(p.Key, null, p.Value.Texto)).ToList()); continue; }
                var l = new List<Dictionary<string, object>>();
                if (x.Nome != y.Nome) l.Add(Prop("(nome)", x.Nome, y.Nome));
                if (!x.Classe.Equals(y.Classe, StringComparison.OrdinalIgnoreCase)) l.Add(Prop("(classe)", x.Classe, y.Classe));
                if (!x.Pai.Equals(y.Pai, StringComparison.OrdinalIgnoreCase) && !(x.Pai == a[0].Nome && y.Pai == b[0].Nome)) l.Add(Prop("(dentro de)", x.Pai, y.Pai));
                Dictionary<string, Valor> px = Mapa(x), py = Mapa(y);
                foreach (string k in py.Keys.Concat(px.Keys.Where(k => !py.ContainsKey(k))))
                {
                    Valor vx, vy;
                    px.TryGetValue(k, out vx);
                    py.TryGetValue(k, out vy);
                    if (vx != null && vy != null && vx.Cru == vy.Cru) continue;
                    l.Add(Prop(k, vx == null ? null : vx.Texto, vy == null ? null : vy.Texto + (vx != null && vx.Texto == vy.Texto ? ", conteúdo diferente" : "")));
                }
                if (l.Count > 0) por(y, "mudou", l);
            }
            foreach (Componente x in a.Where(x => !db.ContainsKey(chave(a, x)))) por(x, "removido", x.Props.Select(p => Prop(p.Key, p.Value.Texto, null)).ToList());
            var ordemA = a.Select(x => chave(a, x)).Where(db.ContainsKey);
            var ordemB = b.Select(x => chave(b, x)).Where(da.ContainsKey);
            return new Dictionary<string, object> { { "componentes", r }, { "ordem", !ordemA.SequenceEqual(ordemB, StringComparer.OrdinalIgnoreCase) } };
        }

        static Dictionary<string, Valor> Mapa(Componente c)
        {
            var r = new Dictionary<string, Valor>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in c.Props) r[p.Key] = p.Value;
            return r;
        }

        /// <summary>Antes ou depois nulo: a propriedade nao estava no arquivo daquele lado (vale o padrao do componente).</summary>
        static Dictionary<string, object> Prop(string nome, string antes, string depois)
        {
            return new Dictionary<string, object> { { "nome", nome }, { "antes", antes }, { "depois", depois } };
        }

        /// <summary>O que mudou na tela do projeto, da base para a origem.</summary>
        public static Dictionary<string, object> Mudancas(Dictionary<string, object> cfg, string rel)
        {
            var a = Comparador.Abrir(cfg, rel, false);
            Func<string, Dictionary<string, object>> lado = k => (Dictionary<string, object>)a[k];
            if (Util.Str(a, "tipo") != "form") throw new Exception("Este arquivo não é uma tela.");
            foreach (string k in new[] { "base", "origem" })
                if (!Util.Bool(lado(k), "existe")) throw new Exception("A tela não existe na " + k + ": não há o que comparar.");
            return Comparar((string[])lado("base")["linhas"], (string[])lado("origem")["linhas"]);
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
