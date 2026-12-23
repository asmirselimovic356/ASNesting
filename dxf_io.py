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


def export_nesting_dxf(filename, result):
    """Izvezi raspored jednog lima u DXF-u, u milimetrima."""
    doc = ezdxf.new("R2010")
    doc.units = ezdxf.units.MM
    msp = doc.modelspace()
    sheet = result["sheet"]
    width, height = float(sheet["width"]), float(sheet["height"])
    doc.layers.new("LIM", dxfattribs={"color": 8})
    doc.layers.new("REZANJE", dxfattribs={"color": 1})
    # Granica lima je na posebnom sloju i može se isključiti u CAM programu.
    msp.add_lwpolyline(
        [(0, 0), (width, 0), (width, height), (0, height)],
        close=True, dxfattribs={"layer": "LIM"}
    )
    for item in result["placed"]:
        poly = item["polygon"]
        attrs = {"layer": "REZANJE"}
        msp.add_lwpolyline(list(poly.exterior.coords)[:-1], close=True, dxfattribs=attrs)
        for ring in poly.interiors:
            msp.add_lwpolyline(list(ring.coords)[:-1], close=True, dxfattribs=attrs)
    doc.saveas(filename)
