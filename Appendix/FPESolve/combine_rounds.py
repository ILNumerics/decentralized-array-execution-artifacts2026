"""Combine the values.csv of several benchmark processes (rounds) into one values.csv for the plot.
Each variant's elapsed times of round k are shifted behind those of round k-1, so the plot shows all samples
of all processes. Header lines ('#': version and system information) of the first process are kept, those of the
others only where they differ. Also writes medians.csv (ID, median over all samples [ms], samples, per-process medians).
usage: python combine_rounds.py <out_dir> <round_dir> [<round_dir> ...]"""
import os, statistics, sys
from collections import defaultdict

out, rounds = sys.argv[1], sys.argv[2:]
rows, offset, allt, perround = [], defaultdict(float), defaultdict(list), defaultdict(list)
header = [f"# combined: {len(rounds)} processes (combine_rounds.py), samples of process k follow those of process k-1"]
for k, rd in enumerate(rounds):
    last, data = defaultdict(float), defaultdict(list)
    for line in open(os.path.join(rd, "values.csv")):
        if line.lstrip().startswith("#"):
            h = line.rstrip("\r\n")
            if k == 0: header.append(h)
            elif h not in header: header.append(f"# process {k + 1}: {h[1:].strip()}")
            continue
        if line.strip():
            i, e, t = (float(x) for x in line.split(","))
            rows.append((i, offset[i] + e, t)); last[i] = max(last[i], e); data[i].append(t)
    for i, v in data.items():
        offset[i] += last[i] + 1000.0; allt[i] += v; perround[i].append(statistics.median(v))
os.makedirs(out, exist_ok=True)
rows.sort(key=lambda r: (r[0], r[1]))
with open(os.path.join(out, "values.csv"), "w", newline="") as f:
    for h in header:
        f.write(h + "\r\n")
    for i, e, t in rows:
        f.write(f"{i:g}, {e}, {t}\r\n")
with open(os.path.join(out, "medians.csv"), "w", newline="") as f:
    f.write("ID, median [ms], samples, per-process medians [ms]\r\n")
    for i in sorted(allt):
        f.write(f"{i:g}, {statistics.median(allt[i]):.1f}, {len(allt[i])}, {' '.join(f'{m:.1f}' for m in perround[i])}\r\n")
print(open(os.path.join(out, "medians.csv")).read())
