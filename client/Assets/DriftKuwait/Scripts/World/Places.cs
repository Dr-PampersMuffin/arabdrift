using UnityEngine;

namespace DriftKuwait
{
    /// Where you are, for the corner label: Salwa and its block (قطعة), the Gulf Road, the Towers, Rumaithiya,
    /// the farms, the desert and the camp.
    public static class Places
    {
        public static (string name, string sub) At(Vector3 p)
        {
            var st = StageRunner.Current;
            if (st != null && st.def != null) return (st.def.placeAr, "المرحلة " + UIKit.Num(st.def.n));
            if (p.z > 1300f && p.x > 60f && p.x < 420f) return ("أبراج الكويت", "شارع الخليج");
            if (p.z > 1080f) return ("شارع الخليج", p.x < -300f ? "الكورنيش" : "البحر");
            if (p.x > 1150f) return ("الرميثية", p.z > 0f ? "الجمعية" : "الدوّار");
            if (p.x < -1150f) return ("المزارع", "طريق المزارع");
            if (p.z < -1500f) return ("الربع الخالي", (p - DesertBuilder.Camp).magnitude < 260f ? "المخيم" : "البر");
            if (p.z < -450f) return ("البر", "طريق البر");
            // Salwa: twelve blocks, numbered west to east, north to south
            int col = Mathf.Clamp(Mathf.FloorToInt((p.x + 450f) / 300f), 0, 2);
            int row = Mathf.Clamp(Mathf.FloorToInt((450f - p.z) / 225f), 0, 3);
            return ("سلوى", "قطعة " + UIKit.Num(row * 3 + col + 1));
        }
    }
}
