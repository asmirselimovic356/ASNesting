import ezdxf
from ezdxf.path import make_path
from shapely.geometry import Polygon, LineString
from shapely.ops import unary_union

def load_dxf_polygons(filename):
    doc = ezdxf.readfile(filename)
    msp = doc.modelspace()
    polys = []
    warnings = []
    for ent in msp:
        try:
            typ = ent.dxftype()
            if typ == "CIRCLE":
                path = make_path(ent)
                pts = [(v.x, v.y) for v in path.flattening(0.5)]
                if len(pts) >= 4:
                    p = Polygon(pts)
                    if p.is_valid and p.area > 0: polys.append(p)
            elif typ in ("LWPOLYLINE", "POLYLINE", "ELLIPSE", "SPLINE", "ARC"):
                path = make_path(ent)
                pts = [(v.x, v.y) for v in path.flattening(0.5)]
                if len(pts) >= 4:
                    if pts[0] != pts[-1]:
                        pts.append(pts[0])
                    p = Polygon(pts)
                    if p.is_valid and p.area > 0: polys.append(p)
            elif typ == "HATCH":
                warnings.append("HATCH entitet je preskočen; koristite zatvorene konture.")
        except Exception:
            continue
    if not polys:
        raise ValueError("Nije pronađena nijedna zatvorena kontura. Provjerite DXF i jedinice.")
    # U ovoj verziji svaka zatvorena kontura se tretira kao zasebna pozicija.
    return polys, warnings
