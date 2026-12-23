from reportlab.lib.pagesizes import A4, landscape
from reportlab.pdfgen import canvas
from reportlab.lib.colors import HexColor, white, black
from reportlab.lib.units import mm
import os

DENSITY={"Čelik":7850,"Inox":8000,"Aluminij":2700}

def create_pdf(path, results, unplaced, kerf, gap, margin):
    c=canvas.Canvas(path,pagesize=landscape(A4))
    pw,ph=landscape(A4)
    c.setFont("Helvetica-Bold",20); c.drawString(18*mm,ph-18*mm,"ASNesting – Izvještaj optimizacije")
    c.setFont("Helvetica",9)
    c.drawString(18*mm,ph-25*mm,f"Plazma | Kerf: {kerf} mm | Razmak: {gap} mm | Margina: {margin} mm")
    total=used=weight=0
    for r in results:
        sh=r["sheet"]; w=float(sh["width"]); h=float(sh["height"])
        total+=r["total_area"]; used+=r["used_area"]
        dens=DENSITY.get(sh.get("material","Čelik"),7850)
        weight += r["total_area"]*float(sh.get("thickness",1))*dens/1e9
        c.setFont("Helvetica-Bold",12)
        c.drawString(18*mm,ph-38*mm,f"Lim {r['sheet_index']}: {w:g} × {h:g} mm | {sh.get('material','Čelik')} {sh.get('thickness',1)} mm")
        scale=min(210*mm/w,125*mm/h)
        ox,oy=25*mm,ph-175*mm
        c.setStrokeColor(black); c.rect(ox,oy,w*scale,h*scale)
        for p in r["placed"]:
            poly=p["polygon"]
            pts=list(poly.exterior.coords)
            c.setFillColor(HexColor(p["color"]))
            path=c.beginPath()
            path.moveTo(ox+pts[0][0]*scale,oy+pts[0][1]*scale)
            for x,y in pts[1:]: path.lineTo(ox+x*scale,oy+y*scale)
            path.close()
            c.drawPath(path,stroke=1,fill=1)
        c.setFont("Helvetica",9)
        c.drawString(250*mm,ph-48*mm,f"Pozicija komada: {len(r['placed'])}")
        c.drawString(250*mm,ph-56*mm,f"Iskorištenje: {r['utilization']:.2f}%")
        c.drawString(250*mm,ph-64*mm,f"Otpad (površina): {r['waste_area']/1e6:.3f} m²")
        c.showPage()
    c.setFont("Helvetica-Bold",16); c.drawString(18*mm,ph-20*mm,"Zbirni izvještaj")
    c.setFont("Helvetica",11)
    util=100*used/total if total else 0
    c.drawString(18*mm,ph-35*mm,f"Ukupno obrađenih limova: {len(results)}")
    c.drawString(18*mm,ph-45*mm,f"Ukupna površina: {total/1e6:.3f} m²")
    c.drawString(18*mm,ph-55*mm,f"Iskorištena površina: {used/1e6:.3f} m²")
    c.drawString(18*mm,ph-65*mm,f"Otpad: {max(0,total-used)/1e6:.3f} m² ({100-util:.2f}%)")
    c.drawString(18*mm,ph-75*mm,f"Procijenjena bruto masa materijala: {weight:.2f} kg")
    c.drawString(18*mm,ph-85*mm,f"Neuklopljene pozicije: {len(unplaced)}")
    if unplaced:
        c.setFont("Helvetica-Bold",10); c.drawString(18*mm,ph-100*mm,"Pozicije koje nisu raspoređene:")
        c.setFont("Helvetica",9)
        for i,p in enumerate(unplaced[:30]):
            c.drawString(22*mm,ph-(108+i*5)*mm,f"{p['name']} – komad {p['serial']}")
    c.save()
