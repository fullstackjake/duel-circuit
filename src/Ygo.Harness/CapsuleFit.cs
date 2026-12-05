namespace Ygo.Harness;

/// <summary>
/// Gus's Time Capsule's rating fit (JAK-54 T2, docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.6): Bradley-Terry maximum
/// likelihood on the Elo scale, P(A beats B) = 1/(1+10^((b-a)/400)), a draw or an unfinished duel half a win each, no
/// first-player term, the mean exactly 1500 over all decks.
/// <para>A deck that won or lost everything has no finite maximum, and a deck with no games no rating at all, so the
/// likelihood carries one small fixed regulariser (<see cref="RegulariserGames"/>): each deck plays that many virtual drawn
/// games against a fixed deck at 1500. It is in the likelihood and in the information, so it also keeps the information
/// matrix invertible. On a 282-game deck it moves the rating by well under an Elo point (the self-test measures it).</para>
/// <para>Solved by Newton's method on the full Hessian with step halving (the penalised log-likelihood is strictly concave),
/// stopped when no rating moves more than <see cref="Tolerance"/> Elo, at most <see cref="MaxIterations"/> steps. The
/// ratings are then shifted to mean 1500 (the regulariser holds the mean only near 1500).</para>
/// <para><c>Se</c> is from the full Fisher information H of the fitted model (regulariser included), with the mean-1500
/// constraint: the reported ratings are C·x with C = I − 11ᵀ/n, so their covariance is C·H⁻¹·C, and Se is the square root
/// of its diagonal, in Elo. Order-free: the rows are sorted first, so any order of the same rows gives the same bits.
/// Deterministic: no <see cref="Random"/>, no clock.</para>
/// </summary>
public static class CapsuleFit
{
    /// <summary>Goes into the vault's rated: line ("fit bt-1"); bump it when the fit's numbers can change.</summary>
    public const string Version = "bt-1";

    /// <summary>
    /// The regulariser: the weight of one virtual drawn game each deck plays against a fixed 1500 deck (half a win, half a loss
    /// at that weight). A quarter game: a whole one moved the pilot's weakest c2002 deck (1178, 300 games) by 2 Elo.
    /// </summary>
    public const double RegulariserGames = 0.25;

    /// <summary>Newton stops when no rating moves more than this many Elo points in a step.</summary>
    public const double Tolerance = 1e-9;

    /// <summary>
    /// Converged means the largest gradient component of the penalised log-likelihood (per Elo) is under this at the end, not
    /// only that the last step was tiny.
    /// </summary>
    public const double GradientTolerance = 1e-8;

    /// <summary>Newton's step cap (a normal fit converges in under 10).</summary>
    public const int MaxIterations = 200;

    private static readonly double C = Math.Log(10) / 400;

    /// <summary>One duel. Score: A's, 1 / 0.5 / 0. Turns &lt;= 0 means "no turn count" (an errored duel): left out of Rating.Turns.</summary>
    public sealed class Row { public int A, B; public double Score; public bool AFirst; public int Game; public int Turns; }

    public sealed class Rating { public double Elo, Se, HalfA, HalfB, FirstPct, SecondPct, Turns; public int Games; }

    /// <summary>The spec's form (3.6): <see cref="Fit(int, IReadOnlyList{Row}, out bool)"/> with the convergence flag dropped.</summary>
    public static Rating[] Fit(int decks, IReadOnlyList<Row> rows) => Fit(decks, rows, out _);

    /// <summary>The fit; <paramref name="converged"/> is false when the whole fit or either half ended above <see cref="GradientTolerance"/>.</summary>
    public static Rating[] Fit(int decks, IReadOnlyList<Row> rows, out bool converged) => Fit(decks, rows, RegulariserGames, MaxIterations, out converged);

    /// <summary>The fit with another regulariser weight (the self-test measures how far the shipped one moves a rating).</summary>
    internal static Rating[] Fit(int decks, IReadOnlyList<Row> rows, double regulariser) => Fit(decks, rows, regulariser, MaxIterations, out _);

    /// <summary>The fit with another regulariser and step cap (the self-test starves it to see <paramref name="converged"/> go false).</summary>
    internal static Rating[] Fit(int decks, IReadOnlyList<Row> rows, double regulariser, int maxIterations, out bool converged)
    {
        if (decks < 0) throw new ArgumentOutOfRangeException(nameof(decks));
        foreach (var r in rows)
            if (r.A < 0 || r.A >= decks || r.B < 0 || r.B >= decks || r.A == r.B || double.IsNaN(r.Score) || r.Score < 0 || r.Score > 1)
                throw new ArgumentException($"capsule fit: a row {r.A} vs {r.B} score {r.Score} is outside {decks} decks or 0..1");
        var sorted = rows.Select(r => new Row { A = r.A, B = r.B, Score = r.Score, AFirst = r.AFirst, Game = r.Game, Turns = r.Turns })
            .OrderBy(r => r.A).ThenBy(r => r.B).ThenBy(r => r.Game).ThenBy(r => r.AFirst).ThenBy(r => r.Score).ThenBy(r => r.Turns).ToList();

        var (elo, se, c0) = Solve(decks, sorted, regulariser, maxIterations);
        var (halfA, _, c1) = Solve(decks, sorted.Where(r => (r.Game & 1) == 0).ToList(), regulariser, maxIterations);
        var (halfB, _, c2) = Solve(decks, sorted.Where(r => (r.Game & 1) == 1).ToList(), regulariser, maxIterations);
        converged = c0 && c1 && c2;

        var result = new Rating[decks];
        var firstScore = new double[decks]; var firstGames = new int[decks];
        var secondScore = new double[decks]; var secondGames = new int[decks];
        var turns = new long[decks]; var turnGames = new int[decks]; var games = new int[decks];
        foreach (var r in sorted)
        {
            int first = r.AFirst ? r.A : r.B, second = r.AFirst ? r.B : r.A;
            double firstGot = r.AFirst ? r.Score : 1 - r.Score;
            firstScore[first] += firstGot; firstGames[first]++;
            secondScore[second] += 1 - firstGot; secondGames[second]++;
            if (r.Turns > 0) { turns[r.A] += r.Turns; turns[r.B] += r.Turns; turnGames[r.A]++; turnGames[r.B]++; }
            games[r.A]++; games[r.B]++;
        }
        for (int i = 0; i < decks; i++)
            result[i] = new Rating
            {
                Elo = elo[i], Se = se[i], HalfA = halfA[i], HalfB = halfB[i],
                FirstPct = firstGames[i] == 0 ? 0 : 100.0 * firstScore[i] / firstGames[i],
                SecondPct = secondGames[i] == 0 ? 0 : 100.0 * secondScore[i] / secondGames[i],
                Turns = turnGames[i] == 0 ? 0 : (double)turns[i] / turnGames[i],
                Games = games[i],
            };
        return result;
    }

    /// <summary>The penalised maximum-likelihood ratings (mean 1500) and their standard errors, over rows in a fixed order.</summary>
    private static (double[] elo, double[] se, bool converged) Solve(int n, List<Row> rows, double reg, int maxIterations)
    {
        var x = new double[n];   // ratings minus 1500
        if (n == 0) return (x, x, true);
        double ll = LogLikelihood(x, rows, reg);
        for (int iter = 0; iter < maxIterations; iter++)
        {
            var (g, h) = GradientAndInformation(x, rows, reg);
            var step = CholeskySolve(h, g);
            // Step halving keeps every step uphill; Newton's full step is taken near the optimum.
            double t = 1, nextLl = double.NegativeInfinity;
            var next = new double[n];
            for (int half = 0; half < 60; half++, t /= 2)
            {
                for (int i = 0; i < n; i++) next[i] = x[i] + t * step[i];
                nextLl = LogLikelihood(next, rows, reg);
                if (nextLl >= ll - 1e-12 * Math.Abs(ll)) break;
            }
            double moved = 0;
            for (int i = 0; i < n; i++) moved = Math.Max(moved, Math.Abs(next[i] - x[i]));
            x = next;
            ll = nextLl;
            if (moved < Tolerance) break;
        }
        var (grad, info) = GradientAndInformation(x, rows, reg);
        bool converged = grad.All(v => Math.Abs(v) < GradientTolerance);
        var inv = Inverse(info);
        // cov = C·H⁻¹·C with C = I − 11ᵀ/n: (H⁻¹)ii − 2·rowmean_i + grand mean.
        var rowMean = new double[n];
        double grand = 0;
        for (int i = 0; i < n; i++)
        {
            double s = 0;
            for (int j = 0; j < n; j++) s += inv[i, j];
            rowMean[i] = s / n;
            grand += s;
        }
        grand /= (double)n * n;
        double mean = 0;
        for (int i = 0; i < n; i++) mean += x[i];
        mean /= n;
        var elo = new double[n];
        var se = new double[n];
        for (int i = 0; i < n; i++)
        {
            elo[i] = 1500 + (x[i] - mean);
            se[i] = Math.Sqrt(Math.Max(0, inv[i, i] - 2 * rowMean[i] + grand));
        }
        return (elo, se, converged);
    }

    /// <summary>log σ(z), without overflow.</summary>
    private static double LogSigmoid(double z) => z >= 0 ? -Math.Log(1 + Math.Exp(-z)) : z - Math.Log(1 + Math.Exp(z));

    private static double Sigmoid(double z) => z >= 0 ? 1 / (1 + Math.Exp(-z)) : Math.Exp(z) / (1 + Math.Exp(z));

    private static double LogLikelihood(double[] x, List<Row> rows, double reg)
    {
        double ll = 0;
        foreach (var r in rows)
        {
            double z = C * (x[r.A] - x[r.B]);
            ll += r.Score * LogSigmoid(z) + (1 - r.Score) * LogSigmoid(-z);
        }
        for (int i = 0; i < x.Length; i++)
        {
            double z = C * x[i];
            ll += reg * (0.5 * LogSigmoid(z) + 0.5 * LogSigmoid(-z));
        }
        return ll;
    }

    /// <summary>The gradient (per Elo) and the Fisher information (per Elo²) of the penalised log-likelihood.</summary>
    private static (double[] g, double[,] h) GradientAndInformation(double[] x, List<Row> rows, double reg)
    {
        int n = x.Length;
        var g = new double[n];
        var h = new double[n, n];
        foreach (var r in rows)
        {
            double p = Sigmoid(C * (x[r.A] - x[r.B]));
            double d = C * (r.Score - p), w = C * C * p * (1 - p);
            g[r.A] += d; g[r.B] -= d;
            h[r.A, r.A] += w; h[r.B, r.B] += w;
            h[r.A, r.B] -= w; h[r.B, r.A] -= w;
        }
        for (int i = 0; i < n; i++)
        {
            double p = Sigmoid(C * x[i]);
            g[i] += reg * C * (0.5 - p);
            h[i, i] += reg * C * C * p * (1 - p);
        }
        return (g, h);
    }

    /// <summary>The lower Cholesky factor of a positive definite matrix.</summary>
    private static double[,] Cholesky(double[,] a)
    {
        int n = a.GetLength(0);
        var l = new double[n, n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j <= i; j++)
            {
                double s = a[i, j];
                for (int k = 0; k < j; k++) s -= l[i, k] * l[j, k];
                if (i == j)
                {
                    if (!(s > 0)) throw new InvalidOperationException("capsule fit: the information matrix is not positive definite");
                    l[i, i] = Math.Sqrt(s);
                }
                else l[i, j] = s / l[j, j];
            }
        return l;
    }

    private static double[] CholeskySolve(double[,] a, double[] b) => Solve(Cholesky(a), b);

    private static double[] Solve(double[,] l, double[] b)
    {
        int n = b.Length;
        var y = new double[n];
        for (int i = 0; i < n; i++)
        {
            double s = b[i];
            for (int k = 0; k < i; k++) s -= l[i, k] * y[k];
            y[i] = s / l[i, i];
        }
        var x = new double[n];
        for (int i = n - 1; i >= 0; i--)
        {
            double s = y[i];
            for (int k = i + 1; k < n; k++) s -= l[k, i] * x[k];
            x[i] = s / l[i, i];
        }
        return x;
    }

    private static double[,] Inverse(double[,] a)
    {
        int n = a.GetLength(0);
        var l = Cholesky(a);
        var inv = new double[n, n];
        for (int j = 0; j < n; j++)
        {
            var e = new double[n];
            e[j] = 1;
            var col = Solve(l, e);
            for (int i = 0; i < n; i++) inv[i, j] = col[i];
        }
        return inv;
    }
}
