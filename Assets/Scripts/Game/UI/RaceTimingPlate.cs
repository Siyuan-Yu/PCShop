using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    // A short diagonal end cap keeps the timing panels readable over the scenery.
    public sealed class RaceTimingPlate : Image
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float cut = Mathf.Min(r.height*.17f,12);
            vh.AddVert(new Vector2(r.xMin,r.yMax),color,Vector2.zero);
            vh.AddVert(new Vector2(r.xMax,r.yMax),color,Vector2.zero);
            vh.AddVert(new Vector2(r.xMax-cut,r.yMin),color,Vector2.zero);
            vh.AddVert(new Vector2(r.xMin,r.yMin),color,Vector2.zero);
            vh.AddTriangle(0,1,2);
            vh.AddTriangle(0,2,3);
        }
    }
}
