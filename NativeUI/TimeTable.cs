using System.Diagnostics;
using System.Text.Json.Nodes;
namespace CupheadTrainingApp.Native;
internal sealed partial class NativeForm {
 void Table(Graphics g,float x,float y,float w){
  const float isleWidth=115,bossWidth=260,labelWidth=isleWidth+bossWidth,rowHeight=32;
  float cell=Math.Max(80,(w-labelWidth)/d.Ranks.Length);
  float fullWidth=labelWidth+d.Ranks.Length*cell;
  horizontal.LargeChange=Math.Max(1,(int)(w*zoom));horizontal.Maximum=Math.Max(horizontal.LargeChange-1,(int)(fullWidth*zoom)-1);horizontal.Value=Math.Min(horizontal.Value,HorizontalMaximum);
  void Cell(float xx,float yy,float width,float height,Color bg,string text,Color ink,int font=16){Fill(g,bg,new RectangleF(xx,yy,width,height));using var pen=new Pen(Blend(ink,bg,.22f),1);g.DrawRectangle(pen,xx,yy,width,height);TextAt(g,text,xx+4,yy+3,width-8,font,ink,true);}
  void RankCells(float yy, double[] values = null, string url = null)
  {
   var viewport = new RectangleF(x + labelWidth, yy, Math.Max(0, w - labelWidth), rowHeight);
   var clip = g.Save();
   g.SetClip(viewport);
   for (int rank = 0; rank < d.Ranks.Length; rank++)
   {
    float xx = viewport.Left + rank * cell - horizontal.Value / zoom;
    var visible = RectangleF.Intersect(new RectangleF(xx, yy, cell, rowHeight), viewport);
    if (visible.Width <= 0) continue;
    string text = values == null ? d.Ranks[rank] : Design.Time(values[rank]);
    Cell(xx, yy, cell, rowHeight, d.RankBg(rank), text, d.RankInk(rank));
    if (rank == 0 && url?.StartsWith("https://") == true)
     Hit(visible, () => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }));
   }
   g.Restore(clip);
   if (values != null)
    Fill(g,d.Light?Design.C("#88719e"):Design.C("#745180"),new RectangleF(x+labelWidth-7,yy,7,rowHeight));
  }
  void HeaderRow(float yy,bool total)
  {
   Cell(x,yy,total?labelWidth:isleWidth,rowHeight,d.Accent,d.T(total?"header.isle-times":"header.islands"),d.Ink);
   if(!total)Cell(x+isleWidth,yy,bossWidth,rowHeight,d.Accent,d.T("header.levels"),d.Ink);
   RankCells(yy);
  }
  HeaderRow(y,false);y+=rowHeight;
  foreach(var isle in d.Isles){var bosses=isle["levels"].AsArray().Select(n=>n.AsObject()).ToArray();float blockH=bosses.Length*rowHeight;var r=new RectangleF(x,y,isleWidth,blockH);IsleTone(g,Design.S(isle,"name"),r,Design.C(Design.S(isle,"color")));using(var ink=new SolidBrush(Design.C(Design.S(isle,"textcolor","#20124d")) ))using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})g.DrawString(d.Name(Design.S(isle,"name")),FontAt(16),ink,new RectangleF(x+6,y,isleWidth-12,blockH),format);
   Line(g,d.Border,x,y,x+w,y,3);
   foreach(var boss in bosses){string name=Design.S(boss,"name");Color bg=Design.C(Design.S(boss,"background")),ink=Design.C(Design.S(boss,"color"));Fill(g,bg,new RectangleF(x+isleWidth,y,bossWidth,rowHeight));ImageAt(g,d.Portrait(name),new RectangleF(x+isleWidth+5,y+2,28,28));TextAt(g,d.Name(name),x+isleWidth+39,y+3,bossWidth-45,16,ink);RankCells(y,d.Times(boss),Design.S(boss,"wrUrl"));y+=rowHeight;}
  }
  y+=14;HeaderRow(y,true);y+=rowHeight;var sum=new double[d.Ranks.Length];
  void TotalRow(double[] values)
  {
   for (int rank = 0; rank < sum.Length; rank++) sum[rank] += values[rank];
   RankCells(y, values);
   y += rowHeight;
  }
  foreach(var isle in d.Isles){var values = new double[sum.Length];
   foreach (var boss in isle["levels"].AsArray()) {
    var times = d.Times(boss.AsObject());
    for (int rank = 0; rank < values.Length; rank++) values[rank] += times[rank];
   }

   IsleTone(g,Design.S(isle,"name"),new RectangleF(x,y,labelWidth,rowHeight),Design.C(Design.S(isle,"color")));TextAt(g,d.Name(Design.S(isle,"name")),x+6,y+3,labelWidth-12,16,Design.C("#20124d"));TotalRow(values);}
  if(d.Route["residual"] is JsonObject residual){Cell(x,y,labelWidth,rowHeight,Color.Gray,d.T("header.residual"),Design.C("#20124d"));TotalRow(d.Times(residual));}
  Cell(x,y,labelWidth,rowHeight,Design.C("#1d595e"),d.T("header.sob"),Design.C("#faeb69"));RankCells(y,sum);y+=rowHeight;contentHeight=y+10;
 }
}
