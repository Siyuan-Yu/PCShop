using System;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    // The tabletop, printed surfaces and loose objects have independent textures. Each
    // sheet is one UI mesh, including its shadows. Input stays on WalkPlayGraphic.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class MarketArtLayer : MaskableGraphic
    {
        private Texture2D _sheet;
        private Action<MarketArtLayer> _draw;
        private VertexHelper _mesh;
        private Vector2 _center;
        private float _scale;
        private float _units;
        public override Texture mainTexture => _sheet;

        internal static MarketArtLayer Create(Transform parent,string sheet,Action<MarketArtLayer> paint,float units=0)
        {
            var layer=Ui.Rect(parent,sheet).Fill().gameObject.AddComponent<MarketArtLayer>();
            layer.raycastTarget=false;
            layer._sheet=Resources.Load<Texture2D>("EventCg/"+sheet);
            layer._draw=paint;
            layer._units=units;
            return layer;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_sheet == null) return;
            var rect = rectTransform.rect;
            // Workbench coordinates are centered. Other scenes use the lower left
            // and the same design width as their pointer and animation code.
            _center=_units>0 ? rect.min : rect.center;
            _scale=_units>0 ? rect.width/_units : WalkPlayGraphic.BenchScale(rect);
            _mesh=mesh;
            _draw(this);
            _mesh=null;
        }

        // Source rectangles use top-left pixel coordinates on the original sheets.
        internal void Print(Rect source,Vector2 p,float w,float h,float angle,Color32 tint)
        {
            float t=angle*Mathf.Deg2Rad;
            var x=new Vector2(Mathf.Cos(t),Mathf.Sin(t))*(w*_scale*.5f);
            var y=Vector2.Perpendicular(x)*(h/w);
            var c=_center+p*_scale;
            float l=source.xMin/_sheet.width, r=source.xMax/_sheet.width;
            float b=1-source.yMax/_sheet.height, a=1-source.yMin/_sheet.height;
            int i=_mesh.currentVertCount;
            _mesh.AddVert(c-x-y,tint,new Vector2(l,b));
            _mesh.AddVert(c-x+y,tint,new Vector2(l,a));
            _mesh.AddVert(c+x+y,tint,new Vector2(r,a));
            _mesh.AddVert(c+x-y,tint,new Vector2(r,b));
            _mesh.AddTriangle(i,i+1,i+2);
            _mesh.AddTriangle(i,i+2,i+3);
        }

        internal void Triangle(Vector2 a,Vector2 b,Vector2 c,Vector2 uvA,Vector2 uvB,Vector2 uvC,Color32 tint)
        {
            int i=_mesh.currentVertCount;
            void Vert(Vector2 pos,Vector2 pix) => _mesh.AddVert(_center+pos*_scale,tint,
                new Vector2(pix.x/_sheet.width,1-pix.y/_sheet.height));
            Vert(a,uvA); Vert(b,uvB); Vert(c,uvC);
            _mesh.AddTriangle(i,i+1,i+2);
        }

        // Use the blank margin of the same sheet of rice paper to cover the stamp.
        // Alpha is interpolated across the stroke, not stamped as individual circles.
        internal void PaperVeil(bool[] exposed,int columns,int rows,float opacity)
        {
            if (opacity <= 0) return;
            int stride=columns+2;
            for(int row=-1;row<=rows;row++)
                for(int col=-1;col<=columns;col++)
                {
                    bool edge=col<0 || col==columns || row<0 || row==rows;
                    var p=WalkPlayGraphic.GrainAt(col,row);
                    float grain=Mathf.Sin(row*7.21f+col*37.66f);
                    var uv=new Vector2((1424+Mathf.PingPong(p.x*1.4f+70,179))/_sheet.width,
                        1-(564+Mathf.PingPong(p.y*1.38f+105,161))/_sheet.height);
                    float a=edge || exposed[row*columns+col] ? 0 : opacity*(242+12*grain);
                    var tint=new Color32(209,188,166,(byte)a);
                    p+=new Vector2(grain*2.7f,1.7f*Mathf.Sin(col*4.54f+row*2.8f));
                    int i=_mesh.currentVertCount;
                    _mesh.AddVert(_center+p*_scale,tint,uv);
                    if(col<0 || row<0) continue;
                    _mesh.AddTriangle(i-stride-1,i-1,i);
                    _mesh.AddTriangle(i-stride-1,i,i-stride);
                }
        }

        internal void Place(Rect source,Vector2 p,float w,float h,float angle=0,float lift=1)
        {
            var delta=new Vector2(3,-4)*lift;
            Print(source,p+delta*1.6f,w+3*lift,h+3*lift,angle,new Color32(58,29,13,46));
            Print(source,p+delta,w,h,angle,new Color32(54,25,14,95));
            Print(source,p,w,h,angle,Color.white);
        }
    }
}
