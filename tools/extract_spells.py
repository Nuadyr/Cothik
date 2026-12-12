#!/usr/bin/env python3
"""Build data/spells.json (structured mechanics only, no book prose) from YOUR copy of the 2024 PHB PDF.

Usage: python3 tools/extract_spells.py path/to/PHB.pdf
Needs poppler-utils (pdftotext). Spell pages are read column by column because the book is two-column.
Printed page = PDF page + 1 for this particular scan; adjust PAGE_OFFSET for other copies.
"""
import re, sys, json, difflib, subprocess, tempfile, pathlib
PAGE_OFFSET=1; FIRST,LAST=238,342          # PDF page range of the spell descriptions in this scan
SCHOOLS=["Abjuration","Conjuration","Divination","Enchantment","Evocation","Illusion","Necromancy","Transmutation"]
CLASSES=["Bard","Cleric","Druid","Paladin","Ranger","Sorcerer","Warlock","Wizard"]
ABIL=["Strength","Dexterity","Constitution","Intelligence","Wisdom","Charisma"]
NAME_FIXES={"MAGIC M ::; SILE":"Magic Missile","M ELF 1 S ACID ARROW":"Melf's Acid Arrow","C OUNTE R SPELL":"Counterspell","CONTI N GENCY":"Contingency"}  # hand-checked OCR repairs
SMALL=re.compile(r"(?<=.)\b(Of|The|To|And|From|With|In|On)\b")
def loose(t):
    g=[re.search(p,t,re.I) for p in (r"Casting\s*Ti\w*:\s*(.*?)\n",r"Rang\w*:\s*(.*?)\n",r"Compon\w+:\s*(.*?)\n",r"Dur\w+:\s*(.*?)\n")]
    return [x.group(1) if x else "?" for x in g] if sum(1 for x in g if x)>=3 else None
hdr=re.compile(r"(?:Level\s*(\d)\s*([A-Za-z ]+?)|([A-Za-z]+)\s+Cantrip)\s*\(([^)]*)\)")
stat=re.compile(r"Casting\s*Time:\s*(.*?)\s*\n\s*Range:\s*(.*?)\s*\n\s*Components:\s*(.*?)\s*\n\s*Duration:\s*([^\n]*)",re.S)
def close(x,pool,cut=0.6):
    m=difflib.get_close_matches(x.strip().capitalize(),pool,n=1,cutoff=cut); return m[0] if m else None
def fx(s): return re.sub(r"\s+"," ",re.sub(r"\bl\b","1",re.sub(r"\bl\s*O\b","10",s))).strip()
def main(pdf):
    tmp=pathlib.Path(tempfile.mkdtemp()); out=[]; review=[]
    for n in range(FIRST,LAST+1):
        for col,x in (("L",0),("R",306)):
            f=tmp/f"{n}{col}.txt"
            subprocess.run(["pdftotext","-f",str(n),"-l",str(n),"-x",str(x),"-y","0","-W","306","-H","792",pdf,str(f)],check=True)
            t=f.read_text(errors="replace"); ms=list(hdr.finditer(t))
            for k,m in enumerate(ms):
                lines=t[:m.start()].rstrip().split("\n"); name=[]
                for line in reversed(lines):
                    l=line.strip()
                    if not l:
                        if name: break
                        continue
                    if l.upper()==l and re.search(r"[A-Z]{2}",l): name.insert(0,l)
                    else: break
                raw=re.sub(r"^[^A-Za-z]+","", " ".join(name)).strip(); name=NAME_FIXES.get(raw) or (SMALL.sub(lambda m:m.group(1).lower(),raw.title().replace("'S","'s")) if raw else None)
                s=stat.search(t[m.end():m.end()+900]); lo=None if s else loose(t[m.end():m.end()+700]); sch=close((m.group(2) or m.group(3)).replace(" ",""),SCHOOLS)
                if not(name and (s or lo) and sch):
                    review.append(dict(pdf_page=n,printed_page=n+PAGE_OFFSET,column=col,guess_name=name,school=sch,stats_found=bool(s))); continue
                body=fx(t[m.end()+(s.end() if s else 400):(ms[k+1].start() if k+1<len(ms) else len(t))]); body=re.sub(r"\bl\s?d(\d)",r"1d\1",body)
                ct,rg,co,du=[fx(x) for x in (s.groups() if s else lo)]
                if difflib.SequenceMatcher(None,du.lower(),"instantaneous").ratio()>0.7: du="Instantaneous"
                cls=sorted({c for tok in re.split(r"[,]",m.group(4)) if (c:=close(re.sub(r"[^A-Za-z]","",tok),CLASSES,0.55))})
                atk=re.search(r"(ranged|melee) spell attack",body,re.I); sv=re.search("("+"|".join(ABIL)+") saving throw",body)
                dm=re.search(r"(\d+d\d+(?: ?\+ ?\d+)?) (Acid|Bludgeoning|Cold|Fire|Force|Lightning|Necrotic|Piercing|Poison|Psychic|Radiant|Slashing|Thunder) damage",body)
                out.append(dict(name=name,name_uncertain=not re.fullmatch(r"[A-Za-z' /-]+",name),level=int(m.group(1)) if m.group(1) else 0,
                    school=sch,classes=cls,casting_time=ct,range=rg,components="".join(c for c in "VSM" if re.search(r"\b"+c+r"\b",co.split("(")[0])),
                    concentration=du.lower().startswith("concentration"),ritual="ritual" in ct.lower(),duration=du,
                    spell_attack=atk.group(1).lower() if atk else None,save=sv.group(1) if sv else None,
                    damage=(dm.group(1).replace(" ","")+" "+dm.group(2)) if dm else None,page=n+PAGE_OFFSET))
    out.sort(key=lambda s:(s["level"],s["name"]))
    root=pathlib.Path(__file__).resolve().parent.parent/"data"
    (root/"spells.json").write_text(json.dumps(out,indent=1)); (root/"spells_review_needed.json").write_text(json.dumps(review,indent=1))
    print(len(out),"spells written;",len(review),"headers need manual review")
if __name__=="__main__": main(sys.argv[1])
