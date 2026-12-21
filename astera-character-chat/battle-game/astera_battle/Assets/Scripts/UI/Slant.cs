using UnityEngine;
using UnityEngine.UI;

namespace Astera.UI
{
    /// 비스듬한 띠. 왼쪽 색에서 오른쪽 색으로 번진다(vertical 이면 위에서 아래로). skew 만큼 윗변이 오른쪽으로 밀린다.
    public class Slant : MaskableGraphic
    {
        public float skew; public bool vertical; public Color left = Color.white, right = Color.white;
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear(); var r = GetPixelAdjustedRect(); Color32 a = left * color, b = right * color;
            v.AddVert(new Vector3(r.xMin, r.yMin), vertical ? b : a, Vector2.zero); v.AddVert(new Vector3(r.xMin + skew, r.yMax), a, Vector2.up);
            v.AddVert(new Vector3(r.xMax, r.yMax), vertical ? a : b, Vector2.one); v.AddVert(new Vector3(r.xMax - skew, r.yMin), b, Vector2.right);
            v.AddTriangle(0, 1, 2); v.AddTriangle(2, 3, 0);
        }
    }
}
