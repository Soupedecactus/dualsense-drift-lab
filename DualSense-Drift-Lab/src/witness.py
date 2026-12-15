"""Compare les retours du stick gauche confirmés avec R1, à durée et direction appariées."""
import csv
import json
import math
import statistics as stat

from analyze import AXES, BASE, read_trace, read_events, radii, radial_stats, rounded
from study import RAW, ROOT, select


def windows(kind):
    path=select(kind)
    _,rows=read_trace(path)
    events=read_events(path,rows)
    ann=json.loads((RAW/"annotations.json").read_text(encoding="utf-8")).get(path.stem,{})
    count={}
    for ev in events:
        k=ev["kind"]
        if not k.startswith("release_") or k in ann.get("exclude",[]) or ev["quality"]!="r1":
            continue
        key=k[8:]+"_"+ev["direction"]
        count[key]=count.get(key,0)+1
        a,b=int(ev["from_us"]),int(ev["to_us"])
        region=[r for r in rows if a+250000<=r.us<b-100000]
        if len(region)<510 or len(region)>550:
            raise ValueError(f"{key} durée incorrecte")
        yield f"{key}_{count[key]}",region


def paired():
    before=dict(list(windows("confirm_left"))+list(windows("slow_left")))
    after=dict(windows("confirm_both"))
    if not (set(before)==set(after) and len(after)==16):
        raise ValueError("Épreuves appariées insuffisantes")
    result=[]
    for key in before:
        a,b=before[key],after[key]
        item={"release":key}
        for prefix,segment in (("before",a),("after",b)):
            for axis,idx in zip(AXES,range(1,5)):
                vals=[s[idx] for s in segment]
                item.update({prefix+"_"+axis+"_median":stat.median(vals),
                             prefix+"_"+axis+"_min":min(vals),prefix+"_"+axis+"_max":max(vals)})
            for side,label in enumerate(("L","R")):
                measures=radial_stats(radii(segment,side))
                for metric in ("rms_pct","p99_pct","maximum_pct"):
                    item[f"{prefix}_{label}_{metric}"]=measures[metric]
        item["reduction_L_pct"]=100*(1-item["after_L_rms_pct"]/item["before_L_rms_pct"])
        result.append(rounded(item))
    with (ROOT/"paired_returns.csv").open("w",encoding="utf8",newline="") as stream:
        writer=csv.DictWriter(stream,fieldnames=list(result[0]))
        writer.writeheader()
        writer.writerows(result)
    summary={}
    for mode in ("all","quick","slow"):
        group={}
        for name,run in (("before",before),("after",after)):
            data=[p for k,v in run.items() if mode=="all" or k.startswith(mode) for p in v]
            group[name]={"n":len(data),"L":radial_stats(radii(data,0)),"R":radial_stats(radii(data,1))}
        group["reduction_L_pct"]=100*(1-group["after"]["L"]["rms_pct"]/group["before"]["L"]["rms_pct"])
        summary[mode]=rounded(group)
    summary["note"]="Avant, seul le stick gauche était sollicité. Après, les deux l'étaient. Ne pas faire de comparaison appariée du stick droit."
    (ROOT/"paired_returns.json").write_text(json.dumps(summary,ensure_ascii=False,indent=2)+"\n",encoding="utf8")
    print("mode / direction / répétition, médianes LX avant et après, RMS gauche avant/après, maximum gauche / droit après")
    for item in result:
        print(item["release"],item["before_LX_median"],item["after_LX_median"],
              *(round(item[k],2) for k in ("before_L_rms_pct","after_L_rms_pct","after_L_maximum_pct","after_R_maximum_pct")))
    print(summary["all"])


if __name__=="__main__":
    paired()
