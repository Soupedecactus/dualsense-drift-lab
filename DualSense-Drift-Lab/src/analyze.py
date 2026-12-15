"""Audit hors ligne du flux HID. Bibliothèque standard, sans accès matériel ni réseau."""
from __future__ import annotations

import argparse
import bisect
import csv
import hashlib
import json
import math
from collections import Counter
from pathlib import Path
from statistics import fmean, median, pstdev
from typing import NamedTuple

BASE = Path(__file__).resolve().parents[1]
AXES = ("LX", "LY", "RX", "RY")
CENTER = 127.5
SCALE = 100 / CENTER
HEADER = ["t_us", *AXES, "seq", "report_id", "status0"]


class Point(NamedTuple):
    us: int
    lx: int
    ly: int
    rx: int
    ry: int
    sequence: int
    report_id: int
    status: int


def quantile(values, q):
    """Nearest rank, inclusive. q = 1 gives the maximum."""
    if not values:
        return None
    return sorted(values)[max(0, math.ceil(len(values) * q) - 1)]


def rounded(obj):
    if isinstance(obj, dict):
        return {k: rounded(v) for k, v in obj.items()}
    if isinstance(obj, (tuple, list)):
        return [rounded(v) for v in obj]
    return round(obj, 7) if isinstance(obj, float) else obj


def read_trace(path):
    if path.suffix != ".csv" or path.name.endswith(".events.csv"):
        raise ValueError(f"{path.name} n'est pas une capture terminée")
    meta = json.loads(path.with_suffix(".json").read_text(encoding="utf-8-sig"))
    if meta["Schema"] != 1 or not meta["Complete"]:
        raise ValueError("Format inconnu ou acquisition incomplète")
    rows = []
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.reader(stream)
        if next(reader) != HEADER:
            raise ValueError("En-tête de capture incorrect")
        for lineno, fields in enumerate(reader, 2):
            row = Point(*map(int, fields))
            if (not rows and row.us != 0) or (rows and row.us < rows[-1].us):
                raise ValueError(f"Horloge incorrecte à la ligne {lineno}")
            if any(not 0 <= v <= 255 for v in row[1:5]):
                raise ValueError(f"Axe invalide à la ligne {lineno}")
            if not -1 <= row.sequence <= 255 or row.report_id not in (1, 49) or not -1 <= row.status <= 255:
                raise ValueError(f"En-tête HID invalide à la ligne {lineno}")
            if meta["Device"]["Transport"] == "USB" and (row.report_id != 1 or min(row.sequence, row.status) < 0):
                raise ValueError(f"Rapport USB incorrect à la ligne {lineno}")
            rows.append(row)
    if len(rows) < 2 or len(rows) != meta["Reports"] or rows[-1].us != meta["DurationUs"] or rows[-1].us <= 0:
        raise ValueError("Le nombre de rapports ou la durée diffère du fichier de métadonnées")
    return meta, rows


def radii(rows, side, center=(CENTER, CENTER)):
    j = 1 + 2 * side
    return [math.hypot(p[j] - center[0], p[j+1] - center[1]) * SCALE for p in rows]


def radial_stats(r):
    return dict(mean_pct=fmean(r), rms_pct=math.sqrt(fmean(v*v for v in r)), median_pct=median(r),
                p95_pct=quantile(r, .95), p99_pct=quantile(r, .99), p999_pct=quantile(r, .999),
                maximum_pct=max(r), above_1_pct=sum(v >= 1 for v in r)*100/len(r),
                nonzero_pct=sum(v > 1e-10 for v in r)*100/len(r))


def summarize_axis(rows, j):
    vals = [r[j] for r in rows]
    med = median(vals)
    mad = median(abs(v - med) for v in vals)
    # Discrete signals often have MAD = 0. Keep one-count dithering out of the outlier category.
    limit = max(2, 4.5 * 1.4826 * mad)
    diffs = [b-a for a, b in zip(vals, vals[1:])]
    blocks = {}
    for p in rows:
        blocks.setdefault((p.us-rows[0].us)//1_000_000, []).append(p[j])
    windows = [median(block) for block in blocks.values() if len(block) >= 10]
    return dict(min=min(vals), max=max(vals), distinct=len(set(vals)), mean=fmean(vals), median=med,
                mean_offset_pct=(fmean(vals)-CENTER)*SCALE, median_offset_pct=(med-CENTER)*SCALE,
                max_abs_pct=max(abs(v-CENTER) for v in vals)*SCALE, sd_counts=pstdev(vals),
                mad_counts=mad, jitter_step_rms_counts=math.sqrt(fmean(d*d for d in diffs)) if diffs else None,
                outlier_threshold_counts=limit, outliers=sum(abs(v-med)>limit for v in vals),
                max_step_counts=max(map(abs, diffs), default=0),
                one_second_medians_range=[min(windows), max(windows)] if windows else None,
                first_last_median_delta=windows[-1]-windows[0] if windows else None,
                mode_counts=Counter(vals).most_common(8))


def rest_stats(rows):
    return {"reports": len(rows), "duration_s": (rows[-1].us-rows[0].us)/1e6,
            "axes": {key:summarize_axis(rows, j+1) for j,key in enumerate(AXES)},
            "sticks": {name:radial_stats(radii(rows, side)) for side,name in enumerate(("L","R"))}}


def timing(rows):
    delta = [b.us-a.us for a,b in zip(rows, rows[1:])]
    steps = Counter((b.sequence-a.sequence)%256 for a,b in zip(rows, rows[1:]) if min(a.sequence,b.sequence) >= 0)
    return dict(hz=(len(rows)-1)*1e6/(rows[-1].us-rows[0].us), median_us=median(delta), p99_us=quantile(delta,.99),
                max_us=max(delta), min_us=min(delta), under_1ms=sum(d<1000 for d in delta),
                over_8ms=sum(d>8000 for d in delta), seq_delta_histogram=dict(steps),
                seq_breaks=sum(n for k,n in steps.items() if k != 1) if steps else None)


def circle_stats(rows, side, bins=36):
    j = 1 + 2*side
    sectors = [[] for _ in range(bins)]
    for p in rows:
        x,y = p[j]-CENTER, p[j+1]-CENTER
        radius = math.hypot(x,y) * SCALE
        if radius >= 60:
            idx = math.floor(math.atan2(y,x)*bins/(2*math.pi)+.5) % bins
            sectors[idx].append(radius)
    envelope = [quantile(s,.95) if len(s)>=4 else None for s in sectors]
    available = [r for r in envelope if r is not None]
    return dict(sectors=bins, sectors_observed=len(available), p95_radius_pct=envelope,
                mean_abs_error_points=fmean(abs(r-100) for r in available) if len(available)==bins else None,
                min_pct=min(available,default=None), max_pct=max(available,default=None))


def read_events(path, rows):
    raw = path.with_suffix(".events.csv")
    if not raw.exists():
        return []
    with raw.open(encoding="utf-8-sig",newline="") as stream:
        events=list(csv.DictReader(stream))
    previous=0
    for i, ev in enumerate(events):
        start, end = int(ev["from_us"]), int(ev["to_us"])
        if int(ev["index"])!=i or start!=previous or end<=start or end>rows[-1].us:
            raise ValueError("Phases discontinues")
        previous=end
    if not events or previous != rows[-1].us:
        raise ValueError("Parcours incomplet")
    return events


def describe_guide(events, rows, annotation=None):
    annotation = annotation or {}
    times=[p.us for p in rows]
    def segment(start, end):
        return rows[bisect.bisect_left(times,start):bisect.bisect_left(times,end)]
    result={"returns": [], "holds": {}, "circles": {}, "sweeps": {}, "rests": {}}
    for i, ev in enumerate(events):
        a,b = int(ev["from_us"]),int(ev["to_us"])
        phase=ev["kind"]
        group=segment(a,b)
        if not group:
            raise ValueError("Phase vide")
        if phase.startswith("release_"):
            prev=events[i-1]
            valid=prev["kind"]==phase.replace("release_","aim_") and prev["direction"]==ev["direction"] and prev["quality"]=="reached"
            tail=segment(b-750000,b)
            values = [median(p[j] for p in tail) for j in range(1,5)]
            status = ("excluded" if phase in annotation.get("exclude", []) else
                      "exploratory" if phase in annotation.get("exploratory", []) else
                      "confirmed" if valid and ev["quality"]=="r1" else "requested" if valid else "missed")
            record=dict(index=i,mode=phase[8:],direction=ev["direction"],target_reached=valid,status=status,
                        from_us=b-750000,to_us=b,tail_medians=values,tail_reports=len(tail))
            for side,key in enumerate(("L","R")):
                c=values[2*side:2*side+2]
                # Distance to its own final median, not a threshold around the ideal center.
                dist=radii(group,side,c)
                last_outside=max((p.us for p,r in zip(group,dist) if r>3),default=a)
                final=radii(tail,side,c)
                record[key]=dict(raw=radial_stats(radii(tail,side)),noise_p95_pct=quantile(final,.95),
                    stable_3pct=last_outside<b-500000, settle_after_cue_s=(last_outside-a)/1e6,
                    returned_near_center=math.hypot(c[0]-CENTER,c[1]-CENTER)<.60*CENTER)
            result["returns"].append(record)
        elif phase.startswith("circle_"):
            result["circles"][phase]={k:circle_stats(group,s) for s,k in enumerate(("L","R"))}
        elif phase.startswith("rest_"):
            result["rests"][phase]=rest_stats(segment(a+2_000_000,b))
        elif phase.startswith(("hold_","micro_")):
            result["holds"][phase]=rest_stats(segment(a+1_500_000,b-250000))
        elif phase.startswith("sweep_"):
            primary=(1,3) if phase=="sweep_x" else (2,4)
            stats={}
            for j in primary:
                vals=[p[j] for p in group]
                jumps=sorted(((abs(p[j]-q[j]),p.us,p[j],q[j]) for p,q in zip(group,group[1:])),reverse=True)
                stats[AXES[j-1]]=dict(min=min(vals),max=max(vals),distinct=len(set(vals)),
                        biggest_steps_counts_us_before_after=jumps[:8],large_steps=sum(d>=10 for d,*_ in jumps))
            result["sweeps"][phase]=stats
    return result


def analyze(path):
    meta,rows=read_trace(path)
    events=read_events(path, rows)
    result={"name":path.name,"sha256":hashlib.sha256(path.read_bytes()).hexdigest(),
            "metadata":meta, "timing":timing(rows)}
    if events:
        notes = path.parent/"annotations.json"
        annotations = json.loads(notes.read_text(encoding="utf-8-sig")) if notes.exists() else {}
        result["annotation"] = annotations.get(path.stem,{})
        result["guide"]=describe_guide(events,rows,result["annotation"])
    elif meta["Kind"].startswith("rest_"):
        result["rest"]=rest_stats(rows)
    else:
        result["unlabelled"]=rest_stats(rows)
    return rounded(result)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("paths",type=Path,nargs="*")
    parser.add_argument("--out",type=Path,default=BASE/"reports"/"private")
    args=parser.parse_args()
    args.out.mkdir(parents=True,exist_ok=True)
    for path in args.paths or sorted((BASE/"captures").glob("*.csv")):
        if path.name.endswith(".events.csv"):
            continue
        data=analyze(path)
        out=args.out/(path.stem+".stats.json")
        out.write_text(json.dumps(data,ensure_ascii=False,indent=2)+"\n",encoding="utf8")
        print(path.name,data["timing"])
        if "rest" in data:
            print("  rest",data["rest"]["sticks"])
        if "guide" in data:
            print("  returns [LX LY RX RY] / p95 around tail median")
            for r in data["guide"]["returns"]:
                print(r["mode"], r["direction"],r["status"], r["tail_medians"],
                      round(r["L"]["noise_p95_pct"],2),round(r["R"]["noise_p95_pct"],2))
            print("  sweeps",data["guide"]["sweeps"])
            for name,rest in data["guide"]["rests"].items():
                print(name,[v["median"] for v in rest["axes"].values()],rest["sticks"])


if __name__=="__main__":
    main()
