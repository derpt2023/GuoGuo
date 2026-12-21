using System;

namespace GuoGuo
{
    internal struct MapDetail
    {
        public const int Capacity=42*42;
        public double X, Y, Dx, Dy;

        // The 160 x 160 frame stores samples at pixel centres, half a pixel
        // from the edge. Sample on this fixed grid while varying the scale of
        // the atlas. Resampling the frame with integer lookups would introduce
        // jumps every time a sample moved over a pixel boundary.
        public static int Extract(MapFrame map, MapDetail[] details)
        {
            int count=0;
            double angle=map.Camera*Math.PI/180;
            double sin=Math.Sin(angle),cos=Math.Cos(angle);
            for(double y=-61.5;y<62;y+=3)
            for(double x=-61.5;x<62;x+=3)
            {
                double r=x*x+y*y;
                if(r<289 || r>3844) continue;
                if(map.Camera>=0)
                {
                    // Omit the two hard edges of the translucent camera cone.
                    double forward=x*sin-y*cos, side=x*cos+y*sin;
                    if(Math.Abs(forward-Math.Abs(side))<5) continue;
                }
                int a=map.Light(x-3,y,1), b=map.Light(x+3,y,1);
                int c=map.Light(x,y-3,1), d=map.Light(x,y+3,1);
                if(a<0 || b<0 || c<0 || d<0) continue;
                int dx=b-a, dy=d-c, power=dx*dx+dy*dy;
                if(power<16) continue;
                // Saturate high contrasts (icons, labels and shadows) while
                // preserving the orientation of weaker terrain edges.
                double weight=1/Math.Sqrt(power+256);
                details[count++]=new MapDetail { X=x,Y=y,Dx=dx*weight,Dy=dy*weight };
            }
            return count;
        }
    }
}
