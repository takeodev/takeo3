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

    /// <summary>
    /// Pedaco da juncao em 3 vias: base[B0, B1), destino[D0, D1) e origem[O0, O1). Tipo: '=' ninguem mudou, 'd' so o destino, 'o' so a origem,
    /// 'i' os dois mudaram do mesmo jeito, 'c' conflito. Repetido: conflito porque o trecho da origem ja existe por perto no destino.
    /// </summary>
    internal sealed class Bloco
    {
        public char Tipo;
        public bool Repetido;
        public int B0, B1, D0, D1, O0, O1;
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

        /// <summary>
        /// Marca as linhas de a e de b sem par do outro lado. Ancora primeiro nas linhas unicas dos dois lados (diff "paciencia"), para que linhas
        /// repetidas (em branco, "begin", "end;") nao juntem blocos sem relacao; entre as ancoras usa a maior sequencia comum.
        /// </summary>
        public static void Marcas(string[] a, string[] b, out bool[] ma, out bool[] mb)
        {
            var mapa = new Dictionary<string, int>(StringComparer.Ordinal);
            int[] ca = Codificar(a, mapa), cb = Codificar(b, mapa);
            MarcarPorAncoras(ca, cb, out ma, out mb);
        }

        static void MarcarPorAncoras(int[] a, int[] b, out bool[] ma, out bool[] mb)
        {
            ma = new bool[a.Length + 1];
            mb = new bool[b.Length + 1];
            int max = a.Length + b.Length + 1;
            Paciencia(a, 0, a.Length, ma, b, 0, b.Length, mb, new int[2 * max + 2], new int[2 * max + 2], max);
        }

        static void Paciencia(int[] a, int la, int ua, bool[] ma, int[] b, int lb, int ub, bool[] mb, int[] desce, int[] sobe, int max)
        {
            while (la < ua && lb < ub && a[la] == b[lb]) { la++; lb++; }
            while (la < ua && lb < ub && a[ua - 1] == b[ub - 1]) { ua--; ub--; }
            if (la == ua || lb == ub) { Lcs(a, la, ua, ma, b, lb, ub, mb, desce, sobe, max); return; }

            // Indice de cada linha que aparece uma unica vez no trecho (-1 = repetida).
            Dictionary<int, int> ua1 = Unicas(a, la, ua), ub1 = Unicas(b, lb, ub);
            var ai = new List<int>();
            var bi = new List<int>();
            for (int i = la; i < ua; i++)
            {
                int j;
                if (ua1[a[i]] == i && ub1.TryGetValue(a[i], out j) && j >= 0) { ai.Add(i); bi.Add(j); }
            }
            if (ai.Count == 0) { Lcs(a, la, ua, ma, b, lb, ub, mb, desce, sobe, max); return; }

            // Maior subsequencia crescente das posicoes em b: as ancoras na mesma ordem dos dois lados.
            var topo = new List<int>();
            var ant = new int[ai.Count];
            for (int k = 0; k < ai.Count; k++)
            {
                int lo = 0, hi = topo.Count;
                while (lo < hi) { int m = (lo + hi) / 2; if (bi[topo[m]] < bi[k]) lo = m + 1; else hi = m; }
                ant[k] = lo > 0 ? topo[lo - 1] : -1;
                if (lo == topo.Count) topo.Add(k); else topo[lo] = k;
            }
            var anc = new List<int>();
            for (int k = topo[topo.Count - 1]; k >= 0; k = ant[k]) anc.Add(k);
            anc.Reverse();
            int pa = la, pb = lb;
            foreach (int k in anc)
            {
                Paciencia(a, pa, ai[k], ma, b, pb, bi[k], mb, desce, sobe, max);
                pa = ai[k] + 1;
                pb = bi[k] + 1;
            }
            Paciencia(a, pa, ua, ma, b, pb, ub, mb, desce, sobe, max);
        }

        static Dictionary<int, int> Unicas(int[] x, int ini, int fim)
        {
            var r = new Dictionary<int, int>();
            for (int i = ini; i < fim; i++) r[x[i]] = r.ContainsKey(x[i]) ? -1 : i;
            return r;
        }

        /// <summary>Para cada linha de b, o indice da linha igual em a (ou -1 se a linha mudou).</summary>
        public static int[] Correspondencia(string[] a, string[] b)
        {
            bool[] ma, mb;
            Marcas(a, b, out ma, out mb);
            var r = new int[b.Length];
            int i = 0;
            for (int j = 0; j < b.Length; j++)
            {
                if (mb[j]) { r[j] = -1; continue; }
                while (i < a.Length && ma[i]) i++;
                r[j] = i++;
            }
            return r;
        }

        public static List<Trecho> Trechos(int[] a, int[] b)
        {
            bool[] ma, mb;
            MarcarPorAncoras(a, b, out ma, out mb);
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
            return Assentar(a, b, lista);
        }

        /// <summary>
        /// Desliza insercoes e remocoes puras sempre para o fim (entre linhas repetidas ha mais de uma posicao possivel). Assim a mesma
        /// alteracao cai no mesmo ponto nos dois diffs da juncao e nao entra duas vezes.
        /// </summary>
        static List<Trecho> Assentar(int[] a, int[] b, List<Trecho> l)
        {
            for (int n = l.Count - 1; n >= 0; n--)
            {
                Trecho t = l[n];
                while (true)
                {
                    int lim = n + 1 < l.Count ? l[n + 1].B0 : a.Length;
                    if (t.B1 >= lim)
                    {
                        if (n + 1 >= l.Count) break;
                        t.B1 = l[n + 1].B1; t.L1 = l[n + 1].L1;
                        l.RemoveAt(n + 1);
                        continue;
                    }
                    bool ins = t.B0 == t.B1, del = t.L0 == t.L1;
                    if (ins && !del && b[t.L0] == b[t.L1] || del && !ins && a[t.B0] == a[t.B1]) { t.B0++; t.B1++; t.L0++; t.L1++; }
                    else break;
                }
            }
            return l;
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
            var r = new ResultadoJuncao();
            foreach (Bloco k in Blocos(cb, cn, cd))
            {
                if (k.Tipo == 'c') { r.Blocos++; r.LinhasConflito += Conflito(r.Linhas, bas, nosso, deles, k, rotNosso, rotBase, rotDeles); }
                else if (k.Tipo == 'o') Copiar(r.Linhas, deles, k.O0, k.O1);
                else Copiar(r.Linhas, nosso, k.D0, k.D1);
            }
            return r;
        }

        /// <summary>Escreve um conflito com os marcadores e devolve quantas linhas ele ocupa, sem contar a abertura e o fechamento.</summary>
        static int Conflito(List<string> r, string[] bas, string[] nosso, string[] deles, Bloco k, string rotNosso, string rotBase, string rotDeles)
        {
            int antes = r.Count;
            r.Add("<<<<<<< " + rotNosso);
            Copiar(r, nosso, k.D0, k.D1);
            r.Add("||||||| " + rotBase);
            Copiar(r, bas, k.B0, k.B1);
            r.Add("=======");
            Copiar(r, deles, k.O0, k.O1);
            r.Add(">>>>>>> " + rotDeles);
            return r.Count - antes - 2;
        }

        static void Copiar(List<string> r, string[] l, int ini, int fim) { for (int i = ini; i < fim; i++) r.Add(l[i]); }

        /// <summary>
        /// Divide as tres versoes em pedacos, na ordem do arquivo. E o unico criterio de juncao do Take3: inventario, comparador e merge assistido
        /// passam por aqui; so muda a chave de comparacao de cada linha (texto puro, ou aparado e convertido).
        /// </summary>
        public static List<Bloco> Blocos(int[] cb, int[] cn, int[] cd)
        {
            List<Trecho> ha = Trechos(cb, cn), hb = Trechos(cb, cd);
            var daBase = new HashSet<int>(cb);
            var novas = new HashSet<int>();
            foreach (int x in cd) if (!daBase.Contains(x)) novas.Add(x);
            var r = new List<Bloco>();
            int pos = 0, pn = 0, pd = 0, ia = 0, ib = 0;
            while (ia < ha.Count || ib < hb.Count)
            {
                int ia0 = ia, ib0 = ib;
                int lo = Math.Min(ia < ha.Count ? ha[ia].B0 : int.MaxValue, ib < hb.Count ? hb[ib].B0 : int.MaxValue), hi = lo;
                for (bool cresceu = true; cresceu; )
                {
                    cresceu = false;
                    while (ia < ha.Count && ha[ia].B0 <= hi) { hi = Math.Max(hi, ha[ia++].B1); cresceu = true; }
                    while (ib < hb.Count && hb[ib].B0 <= hi) { hi = Math.Max(hi, hb[ib++].B1); cresceu = true; }
                }
                Igual(r, pos, lo, ref pn, ref pd);
                var k = new Bloco { B0 = lo, B1 = hi, D0 = pn, D1 = pn + hi - lo, O0 = pd, O1 = pd + hi - lo };
                for (int i = ia0; i < ia; i++) k.D1 += Saldo(ha[i]);
                for (int i = ib0; i < ib; i++) k.O1 += Saldo(hb[i]);
                if (ib == ib0) k.Tipo = 'd';
                else if (IguaisEm(cn, k.D0, k.D1, cd, k.O0, k.O1)) k.Tipo = 'i';
                else
                {
                    k.Repetido = ia == ia0 && JaExiste(hb.GetRange(ib0, ib - ib0), cn, cd, ha, ia, lo, novas);
                    k.Tipo = ia == ia0 && !k.Repetido ? 'o' : 'c';
                }
                r.Add(k);
                pos = hi; pn = k.D1; pd = k.O1;
            }
            Igual(r, pos, cb.Length, ref pn, ref pd);
            return r;
        }

        static void Igual(List<Bloco> r, int de, int ate, ref int pn, ref int pd)
        {
            int n = ate - de;
            if (n <= 0) return;
            r.Add(new Bloco { Tipo = '=', B0 = de, B1 = ate, D0 = pn, D1 = pn + n, O0 = pd, O1 = pd + n });
            pn += n;
            pd += n;
        }

        static int Saldo(Trecho t) { return (t.L1 - t.L0) - (t.B1 - t.B0); }

        static bool IguaisEm(int[] a, int a0, int a1, int[] b, int b0, int b1)
        {
            if (a1 - a0 != b1 - b0) return false;
            for (int i = 0; i < a1 - a0; i++) if (a[a0 + i] != b[b0 + i]) return false;
            return true;
        }

        const int Perto = 200;  // distancia, em linhas, para procurar no destino um bloco que a origem inseriu

        /// <summary>
        /// O bloco que so a origem mudou ja esta no destino, em outro ponto por perto? Entao juntar de novo duplicaria o codigo: vira conflito.
        /// Compara do primeiro ao ultimo trecho com linha nova (que nao existe na base), para nao confundir com "end;" e linhas em branco.
        /// </summary>
        static bool JaExiste(List<Trecho> gb, int[] cn, int[] cd, List<Trecho> ha, int ia, int lo, HashSet<int> novas)
        {
            int centro = ia > 0 ? ha[ia - 1].L1 + lo - ha[ia - 1].B1 : lo;
            foreach (Trecho t in gb)
            {
                int i = t.L0, f = t.L1;
                while (i < f && !novas.Contains(cd[i])) i++;
                while (f > i && !novas.Contains(cd[f - 1])) f--;
                if (i == f) continue;
                int fim = Math.Min(cn.Length - (f - i), centro + Perto);
                for (int p = Math.Max(0, centro - Perto); p <= fim; p++)
                {
                    int k = 0;
                    while (k < f - i && cn[p + k] == cd[i + k]) k++;
                    if (k == f - i) return true;
                }
            }
            return false;
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
