using System;

namespace GuoGuo
{
    internal sealed partial class TeyvatAtlas
    {
        sealed class Patch
        {
            // Each integer candidate has a 56 px margin. The widest sample
            // is 64.5 * 128 / 160 + 1.875 < 54 px from its candidate.
            const int Radius=55, Side=2*Radius+1;
            readonly ushort[] pixels=new ushort[Side*Side];
            readonly MapDetail[] details;
            readonly int count;

            public Patch(TeyvatAtlas atlas,Fix fix,MapDetail[] details,int count)
            {
                this.details=details;
                this.count=count;
                // Match the low-pass filtering of the frame's 3x3 samples.
                // Blur only this candidate, retaining the fractional bits.
                var gray=atlas.gray;
                int stride=atlas.width;
                for(int y=0;y<Side;y++)
                {
                    int p=(fix.Y-Radius+y)*stride+fix.X-Radius;
                    for(int x=0;x<Side;x++,p++)
                        pixels[y*Side+x]=(ushort)(4*gray[p]+gray[p-1]+gray[p+1]+gray[p-stride]+gray[p+stride]);
                }
            }

            double LightAt(double x,double y)
            {
                int i=(int)x,j=(int)y,p=j*Side+i;
                x-=i; y-=j;
                double top=pixels[p]+x*(pixels[p+1]-pixels[p]);
                double bottom=pixels[p+Side]+x*(pixels[p+Side+1]-pixels[p+Side]);
                return (top+y*(bottom-top))/8;
            }

            public double Correlation(double cx,double cy,double diameter)
            {
                double step=diameter/MapFrame.Size,span=3*step,dot=0,power=0;
                for(int i=0;i<count;i++)
                {
                    double x=Radius+cx+details[i].X*step, y=Radius+cy+details[i].Y*step;
                    double dx=LightAt(x+span,y)-LightAt(x-span,y);
                    double dy=LightAt(x,y+span)-LightAt(x,y-span);
                    double energy=dx*dx+dy*dy, weight=1/Math.Sqrt(energy+256);
                    dot+=(dx*details[i].Dx+dy*details[i].Dy)*weight;
                    power+=energy*weight*weight;
                }
                return power<8 ? 0 : dot/Math.Sqrt(power);
            }
        }

        // Estimate the peak inside a bracket. If the peak is outside, move
        // one step and repeat at a smaller spacing on the next pass.
        static double Peak(double left,double middle,double right)
        {
            double curvature=2*middle-left-right;
            if(curvature<=0) return right>left ? 1 : -1;
            return Math.Max(-1,Math.Min(1,(right-left)/(2*curvature)));
        }

        Fix Register(MapFrame map,Fix fix,double diameter)
        {
            var details=new MapDetail[MapDetail.Capacity];
            int count=MapDetail.Extract(map,details);
            if(count<64) return null;
            var patch=new Patch(this,fix,details,count);
            double x=0,y=0,d=diameter;
            double min=Math.Max(45,diameter*.92), max=Math.Min(124,diameter*1.08);
            for(double h=1;h>.07;h*=.5)
            {
                double step=4*h;
                double middle=patch.Correlation(x,y,d);
                double left=patch.Correlation(x,y,d-step);
                double right=patch.Correlation(x,y,d+step);
                d=Math.Max(min,Math.Min(max,d+step*Peak(left,middle,right)));
                middle=patch.Correlation(x,y,d);
                left=patch.Correlation(x-h,y,d);
                right=patch.Correlation(x+h,y,d);
                x+=h*Peak(left,middle,right);
                middle=patch.Correlation(x,y,d);
                left=patch.Correlation(x,y-h,d);
                right=patch.Correlation(x,y+h,d);
                y+=h*Peak(left,middle,right);
            }
            // A solution pinned to the zoom limit is often the first frame
            // after an edited cut. Let the caller try the next coarse scale.
            if((min>45 && d<=min+.1) || (max<124 && d>=max-.1)) return null;
            double energy=0;
            for(int i=0;i<count;i++)
                energy+=details[i].Dx*details[i].Dx+details[i].Dy*details[i].Dy;
            double consistency=patch.Correlation(x,y,d)/Math.Sqrt(energy);
            if(consistency<.56) return null;
            fix.preciseX=fix.X+x+.5;
            fix.preciseY=fix.Y+y+.5;
            fix.diameter=d;
            fix.Score=consistency;
            return fix;
        }
    }
}
