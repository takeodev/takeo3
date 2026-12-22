// Take3 - utilitarios: JSON, CSV, curingas, hash e configuracao.
// Criado por Takeo.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    internal static class Util
    {
        public static readonly Encoding Utf8 = new UTF8Encoding(false);
        public static readonly Encoding Utf8Bom = new UTF8Encoding(true);
        public static readonly CultureInfo PtBr = new CultureInfo("pt-BR");

        static JavaScriptSerializer Ser()
        {
            var s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            s.RecursionLimit = 256;
            return s;
        }

        public static string Json(object o) { return Ser().Serialize(o); }

        /// <summary>JSON seguro para ser colocado dentro de um &lt;script&gt;.</summary>
        public static string JsonScript(object o) { return Json(o).Replace("</", "<\\/"); }

        public static Dictionary<string, object> LerJson(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return new Dictionary<string, object>();
            var o = Ser().DeserializeObject(s) as Dictionary<string, object>;
            return o ?? new Dictionary<string, object>();
        }

        public static Dictionary<string, object> LerJsonArquivo(string arq)
        {
            try { return File.Exists(arq) ? LerJson(File.ReadAllText(arq, Encoding.UTF8)) : new Dictionary<string, object>(); }
            catch { return new Dictionary<string, object>(); }
        }

        public static string Str(Dictionary<string, object> d, string k)
        {
            object v;
            if (d == null || !d.TryGetValue(k, out v) || v == null) return "";
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        public static bool Bool(Dictionary<string, object> d, string k)
        {
            object v;
            if (d == null || !d.TryGetValue(k, out v) || v == null) return false;
            if (v is bool) return (bool)v;
            return Str(d, k).Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        public static Dictionary<string, object> Obj(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v)) { var r = v as Dictionary<string, object>; if (r != null) return r; }
            return new Dictionary<string, object>();
        }

        public static List<string> Lista(Dictionary<string, object> d, string k)
        {
            var r = new List<string>();
            object v;
            if (d == null || !d.TryGetValue(k, out v) || v == null) return r;
            var e = v as IEnumerable;
            if (v is string || e == null) { r.Add(Convert.ToString(v, CultureInfo.InvariantCulture)); return r; }
            foreach (object x in e) if (x != null) r.Add(Convert.ToString(x, CultureInfo.InvariantCulture));
            return r;
        }

        public static List<Dictionary<string, object>> ListaObj(Dictionary<string, object> d, string k)
        {
            var r = new List<Dictionary<string, object>>();
            object v;
            if (d == null || !d.TryGetValue(k, out v) || v == null) return r;
            var e = v as IEnumerable;
            if (e == null) return r;
            foreach (object x in e) { var o = x as Dictionary<string, object>; if (o != null) r.Add(o); }
            return r;
        }

        public static string Sha1(byte[] b)
        {
            using (var h = SHA1.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "");
        }

        public static string HashCurto(string s) { return Sha1(Utf8.GetBytes(s)).Substring(0, 12); }

        /// <summary>Curinga no estilo do Windows (* e ?), sem diferenciar maiusculas.</summary>
        public static Regex Curinga(string padrao)
        {
            string re = "^" + Regex.Escape(padrao.Replace('/', '\\')).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return new Regex(re, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        /// <summary>Nome de pasta valido para o projeto.</summary>
        public static string NomeSeguro(string s)
        {
            s = (s ?? "").Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            s = s.Trim(' ', '.');
            return s.Length == 0 ? "Projeto" : s;
        }

        /// <summary>Grava em arquivo temporario e troca, para nunca deixar arquivo pela metade.</summary>
        public static void GravarTexto(string arq, string texto, Encoding enc)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(arq));
            string tmp = arq + ".tmp";
            File.WriteAllText(tmp, texto, enc);
            if (File.Exists(arq)) File.Replace(tmp, arq, null);
            else File.Move(tmp, arq);
        }

        public static void GravarJson(string arq, object o) { GravarTexto(arq, Json(o), Utf8); }

        // ---------- CSV (separador ";", tudo entre aspas, UTF-8 com BOM para o Excel) ----------
        public static void GravarCsv(string arq, IList<string> colunas, IEnumerable<IDictionary<string, object>> linhas)
        {
            var sb = new StringBuilder();
            sb.Append(LinhaCsv(colunas)).Append("\r\n");
            foreach (var l in linhas)
            {
                var v = new List<string>();
                foreach (string c in colunas)
                {
                    object o;
                    v.Add(l.TryGetValue(c, out o) ? Texto(o) : "");
                }
                sb.Append(LinhaCsv(v)).Append("\r\n");
            }
            GravarTexto(arq, sb.ToString(), Utf8Bom);
        }

        static string Texto(object o)
        {
            if (o == null) return "";
            if (o is bool) return (bool)o ? "True" : "False";
            if (o is double) return ((double)o).ToString(PtBr);
            return Convert.ToString(o, CultureInfo.InvariantCulture);
        }

        static string LinhaCsv(IEnumerable<string> v)
        {
            var sb = new StringBuilder();
            bool primeiro = true;
            foreach (string s in v)
            {
                if (!primeiro) sb.Append(';');
                primeiro = false;
                sb.Append('"').Append((s ?? "").Replace("\"", "\"\"")).Append('"');
            }
            return sb.ToString();
        }

        public static List<Dictionary<string, string>> LerCsv(string arq)
        {
            var r = new List<Dictionary<string, string>>();
            if (!File.Exists(arq)) return r;
            string t = File.ReadAllText(arq, Encoding.UTF8);
            var regs = new List<List<string>>();
            var atual = new List<string>();
            var campo = new StringBuilder();
            bool aspas = false;
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if (aspas)
                {
                    if (c == '"') { if (i + 1 < t.Length && t[i + 1] == '"') { campo.Append('"'); i++; } else aspas = false; }
                    else campo.Append(c);
                }
                else if (c == '"') aspas = true;
                else if (c == ';') { atual.Add(campo.ToString()); campo.Clear(); }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < t.Length && t[i + 1] == '\n') i++;
                    atual.Add(campo.ToString()); campo.Clear();
                    regs.Add(atual); atual = new List<string>();
                }
                else campo.Append(c);
            }
            if (campo.Length > 0 || atual.Count > 0) { atual.Add(campo.ToString()); regs.Add(atual); }
            if (regs.Count == 0) return r;
            List<string> cab = regs[0];
            for (int i = 1; i < regs.Count; i++)
            {
                if (regs[i].Count == 1 && regs[i][0].Length == 0) continue;
                var d = new Dictionary<string, string>();
                for (int c = 0; c < cab.Count; c++) d[cab[c]] = c < regs[i].Count ? regs[i][c] : "";
                r.Add(d);
            }
            return r;
        }

        public static int Int(string s)
        {
            int n;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
        }

        /// <summary>Caminho relativo a pasta do Take3 (para a configuracao continuar valida ao copiar tudo junto).</summary>
        public static string Relativo(string caminho)
        {
            try
            {
                var de = new Uri(App.Raiz.TrimEnd('\\') + "\\");
                var para = new Uri(caminho.TrimEnd('\\') + "\\");
                if (!string.Equals(de.Host, para.Host, StringComparison.OrdinalIgnoreCase)) return "";
                if (Path.GetPathRoot(App.Raiz).ToLowerInvariant() != Path.GetPathRoot(caminho).ToLowerInvariant()) return "";
                return Uri.UnescapeDataString(de.MakeRelativeUri(para).ToString()).Replace('/', '\\').TrimEnd('\\');
            }
            catch { return ""; }
        }

        /// <summary>Usa o caminho salvo; se nao existir mais (outro micro), tenta o relativo a pasta do Take3.</summary>
        public static string Restaurar(string absoluto, string relativo)
        {
            if (!string.IsNullOrEmpty(absoluto) && Directory.Exists(absoluto)) return absoluto;
            if (!string.IsNullOrEmpty(relativo))
            {
                try
                {
                    string p = Path.GetFullPath(Path.Combine(App.Raiz, relativo));
                    if (Directory.Exists(p)) return p;
                }
                catch { }
            }
            return absoluto ?? "";
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
