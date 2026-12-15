"""Construit des ensembles temporels disjoints et exécute le même moteur que l'interface."""
import argparse
import csv
import json
import math
import subprocess
from collections import defaultdict
from pathlib import Path
from statistics import median

from analyze import BASE, read_trace, read_events

ROOT = BASE / "reports" / "private"
RAW = BASE / "captures"


def select(name):
    paths = sorted(RAW.glob("*Z_"+name+".csv"))
    if len(paths) != 1:
        raise ValueError(f"{name} : {len(paths)} correspondances. Préciser la capture dans le protocole.")
    return paths[0]


def build(name, files):
    windows = []
    annotations = json.loads((RAW / "annotations.json").read_text(encoding="utf-8")) if (RAW/"annotations.json").exists() else {}
    for kind, role in files:
        path = select(kind)
        meta, rows = read_trace(path)
        def add(group, phase, start, end):
            windows.append(dict(File=path.name, Group=group, Phase=phase, From=start, Until=end))
        if role in ("center","rest"):
            add(role,kind,0,meta["DurationUs"]+1)
            continue
        evs = read_events(path, rows)
        note = annotations.get(path.stem, {})
        for i, ev in enumerate(evs):
            mode, direction = ev["kind"], ev["direction"]
            a,b = int(ev["from_us"]),int(ev["to_us"])
            if mode in note.get("exclude",[]):
                continue
            if mode.startswith("release_"):
                if not i or evs[i-1]["quality"]!="reached":
                    continue
                confirmed = ev["quality"]=="r1"
                group = ("fit" if role=="guide" and mode=="release_quick" else
                         "confirmed" if confirmed else "requested")
                if mode in note.get("exploratory",[]):
                    group="exploratory"
                # A guard after R1 and before the next cue. A late cue is not treated as ground truth.
                start = a+250000 if confirmed else b-750000
                add(group,f"{i}_{mode}_{direction}",start,b-100000 if confirmed else b)
            elif mode.startswith("rest_"):
                add("post" if mode=="rest_post" else "pre",mode,a+2000000,b)
            elif mode.startswith(("sweep_","circle_")):
                add("sweep" if mode.startswith("sweep") else "circle",mode,a,b)
            elif mode.startswith(("micro_","hold_")):
                add("micro" if mode.startswith("micro") else "hold",mode,a+1500000,b-250000)
    out = ROOT / name
    out.mkdir(exist_ok=True,parents=True)
    manifest=out/"study.json"
    manifest.write_text(json.dumps(dict(Name=name,Windows=windows),indent=2,ensure_ascii=False)+"\n",encoding="utf8")
    subprocess.run([str(BASE/"bin"/"Compare.exe"),str(manifest),str(out)],cwd=BASE,check=True)
    return out


def pooled(rows):
    n=sum(int(r["n"]) for r in rows)
    if not n:
        return None
    return dict(n=n,rms=math.sqrt(sum(int(r["n"])*float(r["rms_pct"])**2 for r in rows)/n),
                peak=max(float(r["max_pct"]) for r in rows),
                nonzero=sum(int(r["n"])*float(r["nonzero_pct"]) for r in rows)/n,
                ge1=sum(int(r["n"])*float(r["ge_1_pct"]) for r in rows)/n,
                max_step=max(float(r["step_max_pct"]) for r in rows),
                minX=min(float(r["min_x"]) for r in rows),maxX=max(float(r["max_x"]) for r in rows),
                minY=min(float(r["min_y"]) for r in rows),maxY=max(float(r["max_y"]) for r in rows))


def aggregate(out):
    by_key=defaultdict(list)
    with (out/"replay.csv").open(newline="",encoding="utf8") as f:
        for record in csv.DictReader(f):
            key=record["model"],record["stick"]
            group=record["group"]
            by_key[key+(group,)].append(record)
            if group=="confirmed":
                by_key[key+(("slow" if "slow" in record["phase"] else "quick"),)].append(record)
            if group in ("rest","pre","post","confirmed"):
                by_key[key+("validation",)].append(record)
    agg={k:pooled(v) for k,v in by_key.items()}
    with (out/"summary.csv").open("w",encoding="utf8",newline="") as f:
        writer=csv.writer(f)
        writer.writerow(["model","stick","group",*next(iter(agg.values())).keys()])
        for k,r in agg.items():
            writer.writerow([*k,*[round(x,8) for x in r.values()]])
    with (out/"probes.csv").open(newline="",encoding="utf8") as f:
        probes={(r["model"],r["stick"]):r for r in csv.DictReader(f)}
    print(out.name,"(L)  RMS%   peak%   nonzero%   gain(6 counts)  delay50(ms)")
    for model,stick in probes:
        if stick!="L": continue
        g=agg[(model,stick,"validation")]
        probe=probes[(model,stick)]
        print(f'{model:14} {g["rms"]:6.2f} {g["peak"]:6.2f} {g["nonzero"]:9.2f} {float(probe["gain_6"]):10.3f} {probe["half_step_ms"]:>10}')
    return agg


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline-only",action="store_true")
    args=parser.parse_args()
    base=[("rest_30s","center"),("rest_60s","rest"),("rest_300s","rest"),("guided","guide"),
          ("confirm_left","witness"),("slow_left","witness"),("rest_usb_baseline","rest")]
    aggregate(build("baseline",base))
    if args.baseline_only: return
    after=[("rest_temp_center","center"),("guided_after","guide")]
    for name in ("rest_temp_60s","rest_temp_300s","rest_temp_after_play"):
        if list(RAW.glob("*Z_"+name+".csv")): after.append((name,"rest"))
    for name in ("confirm_after","slow_after","confirm_both","slow_both"):
        if list(RAW.glob("*Z_"+name+".csv")): after.append((name,"witness"))
    aggregate(build("temporary",after))


if __name__=="__main__":
    main()
