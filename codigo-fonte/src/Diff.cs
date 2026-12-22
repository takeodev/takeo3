// Take3 - comparacao de linhas (diff) e juncao em 3 vias (diff3), sem dependencias externas.
// Criado por Takeo.
using System;
using System.Collections.Generic;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    /// <summary>Trecho alterado: base[B0, B1) foi trocado por lado[L0, L1).</summary>
    internal sealed class Trecho
    {
        public int B0, B1, L0, L1;
    }

    internal sealed class ResultadoJuncao
    {
        public List<string> Linhas = new List<string>();
        public int Blocos;
        public int LinhasConflito;
    }

    internal static class Diff
    {
        /// <summary>Converte as linhas em numeros (linhas iguais = mesmo numero), para comparar rapido.</summary>
        public static int[] Codificar(string[] linhas, Dictionary<string, int> mapa)
        {
            int[] r = new int[linhas.Length];
            for (int i = 0; i < linhas.Length; i++)
            {
                int n;
                if (!mapa.TryGetValue(linhas[i], out n)) { n = mapa.Count; mapa.Add(linhas[i], n); }
                r[i] = n;
            }
            return r;
        }

        /// <summary>Linhas incluidas + removidas entre a e b (equivale ao numstat).</summary>
        public static int ContarAlteradas(string[] a, string[] b)
        {
            var mapa = new Dictionary<string, int>(StringComparer.Ordinal);
            bool[] ma, mb;
            Marcar(Codificar(a, mapa), Codificar(b, mapa), out ma, out mb);
            int n = 0;
            for (int i = 0; i < a.Length; i++) if (ma[i]) n++;
            for (int i = 0; i < b.Length; i++) if (mb[i]) n++;
            return n;
        }

        public static List<Trecho> Trechos(int[] a, int[] b)
        {
            bool[] ma, mb;
            Marcar(a, b, out ma, out mb);
            var lista = new List<Trecho>();
            int i = 0, j = 0;
            while (i < a.Length || j < b.Length)
            {
                if (i < a.Length && j < b.Length && !ma[i] && !mb[j]) { i++; j++; continue; }
                int i0 = i, j0 = j;
                while (i < a.Length && ma[i]) i++;
                while (j < b.Length && mb[j]) j++;
                if (i == i0 && j == j0)
                {
                    // Protecao: nunca deve acontecer; evita laco infinito.
                    if (i < a.Length) i++;
                    if (j < b.Length) j++;
                    lista.Add(new Trecho { B0 = i0, B1 = i, L0 = j0, L1 = j });
                    continue;
                }
                lista.Add(new Trecho { B0 = i0, B1 = i, L0 = j0, L1 = j });
            }
            return lista;
        }

        // ---------- Myers em espaco linear (menor caminho pelo meio) ----------
        static void Marcar(int[] a, int[] b, out bool[] ma, out bool[] mb)
        {
            ma = new bool[a.Length + 1];
            mb = new bool[b.Length + 1];
            int max = a.Length + b.Length + 1;
            int[] desce = new int[2 * max + 2];
            int[] sobe = new int[2 * max + 2];
            Lcs(a, 0, a.Length, ma, b, 0, b.Length, mb, desce, sobe, max);
        }

        static void Lcs(int[] a, int la, int ua, bool[] ma, int[] b, int lb, int ub, bool[] mb, int[] desce, int[] sobe, int max)
        {
            while (la < ua && lb < ub && a[la] == b[lb]) { la++; lb++; }
            while (la < ua && lb < ub && a[ua - 1] == b[ub - 1]) { ua--; ub--; }
            if (la == ua) { while (lb < ub) mb[lb++] = true; return; }
            if (lb == ub) { while (la < ua) ma[la++] = true; return; }
            int x, y;
            Meio(a, la, ua, b, lb, ub, desce, sobe, max, out x, out y);
            if ((x == la && y == lb) || (x == ua && y == ub))
            {
                // Protecao contra recursao sem progresso: marca o trecho todo como alterado.
                for (int i = la; i < ua; i++) ma[i] = true;
                for (int j = lb; j < ub; j++) mb[j] = true;
                return;
            }
            Lcs(a, la, x, ma, b, lb, y, mb, desce, sobe, max);
            Lcs(a, x, ua, ma, b, y, ub, mb, desce, sobe, max);
        }

        static void Meio(int[] a, int la, int ua, int[] b, int lb, int ub, int[] desce, int[] sobe, int max, out int rx, out int ry)
        {
            int kDesce = la - lb, kSobe = ua - ub;
            int delta = (ua - la) - (ub - lb);
            bool impar = (delta & 1) != 0;
            int offDesce = max - kDesce, offSobe = max - kSobe;
            int maxD = ((ua - la + ub - lb) / 2) + 1;
            desce[offDesce + kDesce + 1] = la;
            sobe[offSobe + kSobe - 1] = ua;
            for (int d = 0; d <= maxD; d++)
            {
                for (int k = kDesce - d; k <= kDesce + d; k += 2)
                {
                    int x;
                    if (k == kDesce - d) x = desce[offDesce + k + 1];
                    else
                    {
                        x = desce[offDesce + k - 1] + 1;
                        if (k < kDesce + d && desce[offDesce + k + 1] >= x) x = desce[offDesce + k + 1];
                    }
                    int y = x - k;
                    while (x < ua && y < ub && a[x] == b[y]) { x++; y++; }
                    desce[offDesce + k] = x;
                    if (impar && kSobe - d < k && k < kSobe + d && sobe[offSobe + k] <= desce[offDesce + k])
                    {
                        rx = desce[offDesce + k]; ry = rx - k; return;
                    }
                }
                for (int k = kSobe - d; k <= kSobe + d; k += 2)
                {
                    int x;
                    if (k == kSobe + d) x = sobe[offSobe + k - 1];
                    else
                    {
                        x = sobe[offSobe + k + 1] - 1;
                        if (k > kSobe - d && sobe[offSobe + k - 1] < x) x = sobe[offSobe + k - 1];
                    }
                    int y = x - k;
                    while (x > la && y > lb && a[x - 1] == b[y - 1]) { x--; y--; }
                    sobe[offSobe + k] = x;
                    if (!impar && kDesce - d <= k && k <= kDesce + d && sobe[offSobe + k] <= desce[offDesce + k])
                    {
                        rx = desce[offDesce + k]; ry = rx - k; return;
                    }
                }
            }
            rx = la; ry = lb; // inalcancavel; Lcs trata como sem progresso
        }

        // ---------- juncao em 3 vias (mesmo criterio do diff3 com marcacoes) ----------
        /// <summary>
        /// Junta as alteracoes de "deles" (origem) em "nosso" (destino), a partir da base comum.
        /// Alteracoes iguais nos dois lados nao sao conflito; trechos que se tocam ou se sobrepoem com conteudo diferente sao.
        /// </summary>
        public static ResultadoJuncao Juntar(string[] bas, string[] nosso, string[] deles, string rotNosso, string rotBase, string rotDeles)
        {
            var mapa = new Dictionary<string, int>(StringComparer.Ordinal);
            int[] cb = Codificar(bas, mapa), cn = Codificar(nosso, mapa), cd = Codificar(deles, mapa);
            List<Trecho> ha = Trechos(cb, cn), hb = Trechos(cb, cd);
            var r = new ResultadoJuncao();
            int pos = 0, ia = 0, ib = 0;
            while (ia < ha.Count || ib < hb.Count)
            {
                bool deA = ib >= hb.Count || (ia < ha.Count && ha[ia].B0 <= hb[ib].B0);
                var ga = new List<Trecho>();
                var gb = new List<Trecho>();
                Trecho t = deA ? ha[ia++] : hb[ib++];
                (deA ? ga : gb).Add(t);
                int lo = t.B0, hi = t.B1;
                bool cresceu = true;
                while (cresceu)
                {
                    cresceu = false;
                    while (ia < ha.Count && ha[ia].B0 <= hi) { ga.Add(ha[ia]); hi = Math.Max(hi, ha[ia].B1); ia++; cresceu = true; }
                    while (ib < hb.Count && hb[ib].B0 <= hi) { gb.Add(hb[ib]); hi = Math.Max(hi, hb[ib].B1); ib++; cresceu = true; }
                }
                for (int i = pos; i < lo; i++) r.Linhas.Add(bas[i]);
                if (gb.Count == 0) r.Linhas.AddRange(Montar(bas, nosso, ga, lo, hi));
                else if (ga.Count == 0) r.Linhas.AddRange(Montar(bas, deles, gb, lo, hi));
                else
                {
                    List<string> vn = Montar(bas, nosso, ga, lo, hi), vd = Montar(bas, deles, gb, lo, hi);
                    if (Iguais(vn, vd)) r.Linhas.AddRange(vn);
                    else
                    {
                        r.Blocos++;
                        r.LinhasConflito += vn.Count + 1 + (hi - lo) + 1 + vd.Count;
                        r.Linhas.Add("<<<<<<< " + rotNosso);
                        r.Linhas.AddRange(vn);
                        r.Linhas.Add("||||||| " + rotBase);
                        for (int i = lo; i < hi; i++) r.Linhas.Add(bas[i]);
                        r.Linhas.Add("=======");
                        r.Linhas.AddRange(vd);
                        r.Linhas.Add(">>>>>>> " + rotDeles);
                    }
                }
                pos = hi;
            }
            for (int i = pos; i < bas.Length; i++) r.Linhas.Add(bas[i]);
            return r;
        }

        static List<string> Montar(string[] bas, string[] lado, List<Trecho> trechos, int lo, int hi)
        {
            var r = new List<string>();
            int p = lo;
            foreach (Trecho t in trechos)
            {
                for (int i = p; i < t.B0; i++) r.Add(bas[i]);
                for (int i = t.L0; i < t.L1; i++) r.Add(lado[i]);
                p = t.B1;
            }
            for (int i = p; i < hi; i++) r.Add(bas[i]);
            return r;
        }

        static bool Iguais(List<string> a, List<string> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return false;
            return true;
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
