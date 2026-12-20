"""Paired statistics used by every comparison in the test plan (section 8.3). Pure numpy, seeded."""

from __future__ import annotations

import numpy as np


def paired_bootstrap_ci(a: np.ndarray, b: np.ndarray, iters: int = 10_000, seed: int = 7,
                        alpha: float = 0.05) -> tuple[float, float, float]:
    """Mean of (b - a) and its percentile CI, resampling questions (pairs stay together)."""
    d = np.asarray(b, float) - np.asarray(a, float)
    rng = np.random.default_rng(seed)
    idx = rng.integers(0, len(d), size=(iters, len(d)))
    means = d[idx].mean(axis=1)
    lo, hi = np.quantile(means, [alpha / 2, 1 - alpha / 2])
    return float(d.mean()), float(lo), float(hi)


def sign_flip_p(a: np.ndarray, b: np.ndarray, iters: int = 20_000, seed: int = 11,
                alternative: str = "greater") -> float:
    """Permutation test on paired differences: randomly flip the sign of each difference.
    alternative: greater (b > a), less (b < a), two-sided."""
    d = np.asarray(b, float) - np.asarray(a, float)
    observed = d.mean()
    rng = np.random.default_rng(seed)
    signs = rng.choice([-1.0, 1.0], size=(iters, len(d)))
    null = (signs * d).mean(axis=1)
    if alternative == "greater":
        hits = (null >= observed - 1e-12).sum()
    elif alternative == "less":
        hits = (null <= observed + 1e-12).sum()
    else:
        hits = (np.abs(null) >= abs(observed) - 1e-12).sum()
    return float((hits + 1) / (iters + 1))


def holm(pvalues: dict[str, float], alpha: float = 0.05) -> dict[str, dict[str, float | bool]]:
    """Holm-Bonferroni step-down. Returns adjusted p and rejection per hypothesis."""
    order = sorted(pvalues, key=pvalues.get)
    m = len(order)
    out: dict[str, dict[str, float | bool]] = {}
    running = 0.0
    still = True
    for i, name in enumerate(order):
        adj = min(1.0, (m - i) * pvalues[name])
        running = max(running, adj)
        reject = still and pvalues[name] <= alpha / (m - i)
        still = still and reject
        out[name] = {"p": pvalues[name], "p_holm": running, "reject": reject}
    return out
