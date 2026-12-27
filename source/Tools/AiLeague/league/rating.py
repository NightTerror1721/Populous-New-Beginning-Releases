"""Bradley-Terry ratings on the Elo scale from fractional game scores, with bootstrap confidence intervals.

A game between a and b gives a a score s in [0, 1] (win 1, loss 0, undecided = share of people) and b 1 - s.
Model: P(a beats b) = 1 / (1 + 10 ** ((r_b - r_a) / 400)), fitted by maximum likelihood (MM iterations); the
reference id is pinned at 0.
"""
import math
import random


def expected(ra, rb):
    """Expected score of a rating ra against rb."""
    return 1.0 / (1.0 + 10.0 ** ((rb - ra) / 400.0))


def fit(games, reference=None, iterations=2000):
    """games: list of (a, b, score_of_a). Returns {id: rating}.

    Hunter's MM algorithm for Bradley-Terry with fractional wins: gamma_i = W_i / sum_j n_ij / (gamma_i + gamma_j).
    A weak prior (one draw against a fixed ghost of strength 1) keeps all-win / all-loss players finite. Elo =
    400 log10(gamma_i / gamma_reference).
    """
    ids = sorted({g[0] for g in games} | {g[1] for g in games})
    if not ids:
        return {}
    pinned = reference if reference in ids else ids[0]
    wins = {i: 0.5 for i in ids}          # the prior's half win
    pairs = {}
    for a, b, s in games:
        wins[a] += s
        wins[b] += 1 - s
        pairs[(a, b)] = pairs.get((a, b), 0) + 1
    gamma = {i: 1.0 for i in ids}
    for _ in range(iterations):
        denom = {i: 1.0 / (gamma[i] + 1.0) for i in ids}   # the ghost game
        for (a, b), n in pairs.items():
            d = n / (gamma[a] + gamma[b])
            denom[a] += d
            denom[b] += d
        new = {i: wins[i] / denom[i] for i in ids}
        change = max(abs(math.log(new[i] / gamma[i])) for i in ids)
        gamma = new
        if change < 1e-7:
            break
    ref = gamma[pinned]
    return {i: 400.0 * math.log10(gamma[i] / ref) for i in ids}


def bootstrap(games, reference=None, samples=200, seed=1, level=0.90):
    """{id: (low, high)} confidence interval of each rating by resampling games."""
    rng = random.Random(seed)
    draws = {}
    for _ in range(samples):
        pick = [games[rng.randrange(len(games))] for _ in games]
        if reference is not None and not any(reference in (g[0], g[1]) for g in pick):
            continue  # pinning another id would shift every rating of this sample
        for i, v in fit(pick, reference, iterations=500).items():
            draws.setdefault(i, []).append(v)
    out = {}
    lo_q, hi_q = (1 - level) / 2, 1 - (1 - level) / 2
    for i, vals in draws.items():
        vals.sort()
        out[i] = (vals[int(lo_q * (len(vals) - 1))], vals[int(hi_q * (len(vals) - 1))])
    return out


def pair_table(games):
    """{(a, b): (score_sum_of_a, games)} for every ordered pair seen (a < b by name)."""
    t = {}
    for a, b, s in games:
        if a > b:
            a, b, s = b, a, 1 - s
        cur = t.get((a, b), (0.0, 0))
        t[(a, b)] = (cur[0] + s, cur[1] + 1)
    return t


def win_ci(scores, level=0.90):
    """Mean score and a normal-approximation interval (scores in [0, 1])."""
    n = len(scores)
    if n == 0:
        return 0.0, 0.0, 0.0
    m = sum(scores) / n
    var = sum((x - m) ** 2 for x in scores) / max(1, n - 1)
    z = 1.645 if level == 0.90 else 1.96
    half = z * math.sqrt(var / n)
    return m, m - half, m + half
