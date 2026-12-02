namespace CupheadTrainingApp.Native;
internal sealed partial class NativeForm {
 readonly Dictionary<string,RectangleF> headerIcons=new();
 readonly Dictionary<string,(double From,double To,double Started)> iconTweens=new();
 readonly System.Windows.Forms.Timer iconTimer=new(){Interval=16};
 void InitIconMotion(){iconTimer.Tick+=(_,_)=>{if(iconTweens.Values.All(t=>Clock-t.Started>=.12))iconTimer.Stop();base.Invalidate();};FormClosed+=(_,_)=>iconTimer.Dispose();}
 static double IconValue((double From,double To,double Started)t,double now){double p=Math.Clamp((now-t.Started)/.12,0,1);return t.From+(t.To-t.From)*(1-Math.Pow(1-p,3));}
 void UpdateIconHover(){foreach(var pair in headerIcons){double target=pair.Value.Contains(new PointF(mouse.X/zoom,mouse.Y/zoom))?1:0;iconTweens.TryGetValue(pair.Key,out var old);if(old.To==target)continue;iconTweens[pair.Key]=(IconValue(old,Clock),target,Clock);iconTimer.Start();}}
 void PaintAnimatedIcons(Graphics g){foreach(var pair in headerIcons){if(!iconTweens.TryGetValue(pair.Key,out var tween))continue;double value=IconValue(tween,Clock);if(value<=0)continue;var r=pair.Value;float expand=(float)value*.06f;var area=RectangleF.FromLTRB(r.Left-r.Width*expand,r.Top-r.Height*expand,r.Right+r.Width*expand,r.Bottom+r.Height*expand);ImageAt(g,pair.Key,area);MarkDirectOverlay(area);}}
}
