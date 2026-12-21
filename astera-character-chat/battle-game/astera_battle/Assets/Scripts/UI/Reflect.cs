using UnityEngine;
using UnityEngine.UI;

namespace Astera.UI
{
    /// 바닥에 비친 그림: 아래로 갈수록 사라진다.
    public class Reflect : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper vh)
        {
            var r = graphic.rectTransform.rect; var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++) { vh.PopulateUIVertex(ref v, i); if (v.position.y < r.center.y) { var c = v.color; c.a = 0; v.color = c; } vh.SetUIVertex(v, i); }
        }
    }
}
