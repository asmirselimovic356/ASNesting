from shapely.affinity import rotate, translate


def _candidate_positions(sheet_w, sheet_h, step, obstacles, margin):
    """Kandidatske tacke: mreza + poravnanje uz granice vec postavljenih kontura."""
    xs = {0.0}
    ys = {0.0}
    x = step
    while x <= sheet_w:
        xs.add(round(x, 4)); x += step
    y = step
    while y <= sheet_h:
        ys.add(round(y, 4)); y += step
    # Dodaj pozicije uz bounding-box rubove ranije postavljenih dijelova.
    for obs in obstacles:
        minx, miny, maxx, maxy = obs.bounds
        xs.update((max(0.0, minx - margin), max(0.0, maxx - margin)))
        ys.update((max(0.0, miny - margin), max(0.0, maxy - margin)))
    return sorted(xs), sorted(ys)


def run_nesting(parts, sheets, margin=10.0, gap=2.0, step=10.0,
                rotations=None, angle_step=15.0):
    """Heuristicki true-shape nesting za nepravilne 2D poligone.

    Konture se provjeravaju kao stvarni poligoni (ukljucujuci konkavne oblike),
    a ne kao pravougaonici. Rotacija je podesiva po koraku u stepenima.
    Ovo je heuristika, ne dokaz globalno optimalnog rjesenja.
    """
    if rotations is None:
        angle_step = max(1.0, min(90.0, float(angle_step)))
        count = max(1, int(round(360.0 / angle_step)))
        rotations = [i * 360.0 / count for i in range(count)]

    expanded = []
    for part in parts:
        geom = part["polygon"]
        if geom.is_empty or geom.area <= 0:
            continue
        for i in range(int(part["qty"])):
            expanded.append((part, i + 1))
    # Veliki i tesko uklopivi dijelovi prvi.
    expanded.sort(key=lambda z: (z[0]["polygon"].area,
                                 z[0]["polygon"].length), reverse=True)

    stock = []
    for sh in sheets:
        for _ in range(int(sh["qty"])):
            stock.append({"sheet": sh, "placed": []})

    results, unplaced = [], []
    for part, serial in expanded:
        placed = False
        for stock_item in stock:
            sh = stock_item["sheet"]
            W = float(sh["width"]) - 2 * margin
            H = float(sh["height"]) - 2 * margin
            if W <= 0 or H <= 0:
                continue
            obstacles = [p["expanded"] for p in stock_item["placed"]]
            xs, ys = _candidate_positions(W, H, max(1.0, float(step)), obstacles, margin)
            for angle in rotations:
                geom = rotate(part["polygon"], angle, origin="centroid", use_radians=False)
                minx, miny, maxx, maxy = geom.bounds
                geom = translate(geom, xoff=-minx, yoff=-miny)
                pw, ph = geom.bounds[2], geom.bounds[3]
                if pw > W or ph > H:
                    continue
                for y in ys:
                    if y + ph > H + 1e-7:
                        continue
                    for x in xs:
                        if x + pw > W + 1e-7:
                            continue
                        candidate = translate(geom, xoff=x + margin, yoff=y + margin)
                        expanded_geom = candidate.buffer(max(0.0, gap) / 2,
                                                         join_style="mitre") if gap > 0 else candidate
                        # prepared geometry ubrzava testove kod mnogo pozicija
                        if any(expanded_geom.intersects(o) for o in obstacles):
                            continue
                        stock_item["placed"].append({
                            "name": part["name"], "serial": serial,
                            "polygon": candidate, "expanded": expanded_geom,
                            "area": part["polygon"].area,
                            "color": part.get("color", "#4f8fd8"),
                            "angle": round(float(angle), 2)
                        })
                        placed = True
                        break
                    if placed:
                        break
                if placed:
                    break
            if placed:
                break
        if not placed:
            unplaced.append({"name": part["name"], "serial": serial})

    for idx, item in enumerate(stock):
        if item["placed"]:
            sh = item["sheet"]
            used = sum(p["area"] for p in item["placed"])
            total = float(sh["width"]) * float(sh["height"])
            results.append({
                "sheet_index": idx + 1, "sheet": sh,
                "placed": item["placed"], "used_area": used,
                "total_area": total,
                "utilization": 100 * used / total if total else 0,
                "waste_area": max(0, total - used)
            })
    return results, unplaced
