"""Fetch CC0 (public domain) photo-scanned PBR materials and an HDR sky from Poly Haven into Resources/DriftKuwait/Tex.
Runs on the CI build machine (which has internet); the game falls back to its own textures when a file is missing.
Every asset on Poly Haven is CC0: free for commercial use, no attribution required (we credit them anyway)."""
import json, os, sys, urllib.request

OUT = os.path.join(os.path.dirname(__file__), "../../client/Assets/DriftKuwait/Resources/DriftKuwait/Tex")
API = "https://api.polyhaven.com"
UA = {"User-Agent": "q8drift-build/1.0 (+https://embur.world)"}

# our name -> (candidate ids in order of preference, category to search if none of them exist)
TEX = {
    "pbr_asphalt": (["asphalt_02", "asphalt_track", "rough_asphalt", "asphalt_01"], "asphalt"),
    "pbr_plaster": (["beige_wall_001", "plastered_wall_02", "painted_plaster_wall", "rough_plaster_02"], "plaster"),
    "pbr_paving": (["patterned_paving_02", "paving_stones_04", "patterned_concrete_pavers", "square_floor_patern_01"], "floor"),
    "pbr_sand": (["coast_sand_01", "sand_01", "aerial_beach_01", "sandy_gravel_02"], "sand"),
    "pbr_concrete": (["concrete_floor_02", "concrete_wall_008", "concrete_floor_worn_001"], "concrete"),
}
HDRI = (["kloofendal_43d_clear_puresky", "kloofendal_48d_partly_cloudy_puresky", "qwantani_puresky", "syferfontein_0d_clear_puresky"], "skies")


def get(url):
    with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60) as r:
        return r.read()


def files(asset_id):
    try:
        return json.loads(get(f"{API}/files/{asset_id}"))
    except Exception:
        return None


def search(kind, cat):
    try:
        d = json.loads(get(f"{API}/assets?t={kind}&c={cat}"))
        ids = sorted(d, key=lambda k: -d[k].get("download_count", 0))
        if kind == "hdris":
            ids = [i for i in ids if "puresky" in i] + ids
        return ids[:6]
    except Exception:
        return []


def pick(fdict, key, res, fmt):
    m = fdict.get(key) or {}
    for r in [res, "2k", "1k", "4k"]:
        if r in m and fmt in m[r]:
            return m[r][fmt]["url"]
    return None


def save(url, name):
    data = get(url)
    p = os.path.join(OUT, name)
    open(p, "wb").write(data)
    print(f"  {name} {len(data)//1024} KB")


def main():
    os.makedirs(OUT, exist_ok=True)
    credits = []
    for ours, (cands, cat) in TEX.items():
        done = False
        for aid in cands + search("textures", cat):
            f = files(aid)
            if not f:
                continue
            d = pick(f, "Diffuse", "2k", "jpg")
            n = pick(f, "nor_gl", "2k", "jpg") or pick(f, "nor_gl", "2k", "png")
            if not d:
                continue
            print(ours, "<-", aid)
            save(d, ours + ".jpg")
            if n:
                save(n, ours + "_n" + os.path.splitext(n)[1])
            credits.append(aid)
            done = True
            break
        if not done:
            print(ours, "not available, the game keeps its own texture")
    for aid in HDRI[0] + search("hdris", HDRI[1]):
        f = files(aid)
        # The tone-mapped photo of the sky (normal range JPG). The raw .hdr has the sun at thousands of times white,
        # which blew the whole scene out to white on iPhone when used for lighting.
        u = f and ((f.get("tonemapped") or {}).get("url"))
        if u:
            print("sky_hdri <-", aid, "(tonemapped)")
            save(u, "sky_hdri.jpg")
            credits.append(aid)
            break
    # a real overcast sky for rain and storms (tone-mapped photo)
    cands = ["kloofendal_overcast_puresky", "overcast_soil_puresky", "kloofendal_overcast"]
    more = [i for i in search("hdris", "skies") if "overcast" in i or "cloudy" in i or "storm" in i]
    try:
        d = json.loads(get(f"{API}/assets?t=hdris&s=overcast"))
        more += [i for i in d if "overcast" in i or "cloud" in i]
    except Exception:
        pass
    for aid in cands + more:
        f = files(aid)
        u = f and ((f.get("tonemapped") or {}).get("url"))
        if u:
            print("sky_overcast <-", aid, "(tonemapped)")
            save(u, "sky_overcast.jpg")
            credits.append(aid)
            break
    credits += fetch_terrain()
    open(os.path.join(OUT, "cc0_credits.txt"), "w").write("Poly Haven (CC0): " + ", ".join(credits) + "\n")


# The stage terrains' four layers (Dr Z's layer names): real photo-scanned ground from Poly Haven, 1k (a terrain tiles
# them every few metres). Preferred ids first; otherwise the most downloaded texture whose name or tags hold every word
# of one of the keyword sets.
TERRAIN = {
    "Asphalt": (["asphalt_02", "rough_asphalt", "asphalt_01"], [["asphalt"]]),
    "Asphalt_Wet": (["asphalt_02", "asphalt_01"], [["asphalt"]]),
    "Asphalt_Patched": (["asphalt_track", "asphalt_pit_lane", "asphalt_01"], [["asphalt"]]),
    "Concrete": (["concrete_floor_02", "concrete_floor_worn_001", "concrete_pavement"], [["concrete", "floor"], ["concrete"]]),
    "Pavers_Limestone": (["patterned_paving_02", "paving_stones_04", "patterned_concrete_pavers"], [["paving"], ["pavers"], ["cobblestone"]]),
    "Rock_Limestone": (["rock_face", "rocky_terrain_02", "rock_wall_08", "dry_riverbed_rock"], [["rock", "terrain"], ["rocky"], ["rock"]]),
    "Gravel": (["gravelly_sand", "gravel_floor", "gravel_concrete_03"], [["gravel"]]),
    "Sand_Dune": (["coast_sand_01", "aerial_beach_01", "sand_01"], [["sand"]]),
    "Sand_Rippled": (["coast_sand_05", "sand_01", "aerial_beach_02"], [["sand", "ripple"], ["sand"]]),
    "Sand_Track": (["sandy_gravel_02", "sandy_gravel", "coast_sand_rocks_02"], [["sandy"], ["sand", "gravel"]]),
    "Sand_Red": (["red_sand", "red_dirt_mud_01", "aerial_red_sand"], [["red", "sand"], ["red", "dirt"]]),
    "Grass_Dry": (["dry_ground_01", "aerial_grass_rock", "brown_mud_leaves_01"], [["dry", "grass"], ["grass", "ground"]]),
    "Snow": (["snow_02", "snow_field_aerial", "snow_03"], [["snow"]]),
    "Mud_Wet": (["brown_mud_02", "mud_forest", "brown_mud"], [["mud"]]),
    "Rock_Sandstone": (["red_sandstone_wall", "sandstone_cracks", "sandstone"], [["sandstone"], ["rock", "red"]]),
    "Salt_Crust": (["dry_ground_rocks", "cracked_ground", "dry_cracked_mud"], [["cracked"], ["salt"], ["dry", "ground"]]),
    "Soil_Farm": (["brown_mud_dry", "dirt", "aerial_mud_1", "forrest_ground_01"], [["soil"], ["dirt"], ["mud", "dry"]]),
    "Forest_Floor": (["forrest_ground_01", "forest_ground_04", "brown_mud_leaves_01"], [["forest", "ground"], ["leaves"]]),
}


def fetch_terrain():
    credits = []
    try:
        all_tex = json.loads(get(f"{API}/assets?t=textures"))
    except Exception:
        all_tex = {}

    def by_words(words):
        hits = []
        for aid, a in all_tex.items():
            text = " ".join([aid, a.get("name", "")] + list(a.get("tags", [])) + list(a.get("categories", []))).lower()
            if all(w in text for w in words):
                hits.append((-a.get("download_count", 0), aid))
        return [aid for _, aid in sorted(hits)[:4]]

    for layer, (ids, words) in TERRAIN.items():
        cands = list(ids)
        for w in words:
            cands += by_words(w)
        done = False
        for aid in cands:
            f = files(aid)
            if not f:
                continue
            d = pick(f, "Diffuse", "1k", "jpg")
            n = pick(f, "nor_gl", "1k", "jpg") or pick(f, "nor_gl", "1k", "png")
            if not d:
                continue
            print("ter_" + layer, "<-", aid)
            save(d, "ter_" + layer + ".jpg")
            if n:
                save(n, "ter_" + layer + "_n" + os.path.splitext(n)[1])
            credits.append(aid)
            done = True
            break
        if not done:
            print("ter_" + layer, "not available, the stage uses a stand-in")
    return credits


if __name__ == "__main__":
    try:
        main()
    except Exception as e:   # never fail the build over optional art
        print("fetch_cc0 failed:", e)
    sys.exit(0)
