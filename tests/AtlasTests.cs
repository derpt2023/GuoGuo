using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace GuoGuo
{
    internal static class AtlasTests
    {
        static void Check(bool value,string text)
        {
            if (!value) throw new Exception("Atlas: " + text);
        }

        static Bitmap Mini(Bitmap world,double x,double y,int size,float direction,
            double diameter=90,bool icons=false)
        {
            var image = new Bitmap(size,size);
            using (var g=Graphics.FromImage(image))
            {
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.DrawImage(world,new RectangleF(0,0,size,size),
                    new RectangleF((float)(x-diameter/2),(float)(y-diameter/2),
                        (float)diameter,(float)diameter),GraphicsUnit.Pixel);
                using(var light = new SolidBrush(Color.FromArgb(43, Color.White)))
                    g.FillPie(light,0,0,size,size,direction,90);
                g.TranslateTransform(size/2f,size/2f);
                g.ScaleTransform(size/192f,size/192f);
                g.RotateTransform(direction);
                g.FillPolygon(Brushes.DeepSkyBlue,new[]{new Point(0,-11),new Point(10,9),new Point(0,6),new Point(-10,9)});
                if(icons)
                    for(int k=0;k<18;k++)
                    {
                        float r=29+11*(k%5);
                        g.FillEllipse(Brushes.White,r-5,-5,10,10);
                        g.RotateTransform(137);
                    }
            }
            return image;
        }

        static void TestPair(string path, Point game, Point guide)
        {
            var atlas=new TeyvatAtlas(path);
            using (var world=new Bitmap(path))
            using (var a=Mini(world,game.X,game.Y,214,0))
            using (var b=Mini(world,guide.X,guide.Y,72,110))
            using (var nav=new Navigator())
            {
                var local=MapFrame.Read(a); var video=MapFrame.Read(b);
                var p=atlas.Search(local, MapMatch.AtlasDiameter, null);
                var q=atlas.Search(video, MapMatch.AtlasDiameter, null);
                Check(p!=null && q!=null,"non-overlapping minimaps");
                Check(Math.Abs(p.X-game.X)<=1 && Math.Abs(p.Y-game.Y)<=1,"game position");
                Check(Math.Abs(q.X-guide.X)<=1 && Math.Abs(q.Y-guide.Y)<=1,"guide position");
                var match=MapMatch.FromAtlas(q.WorldX-p.WorldX,q.WorldY-p.WorldY);
                double expected = Math.Sqrt(Math.Pow(game.X-guide.X,2)+Math.Pow(game.Y-guide.Y,2))*4;
                Check(Math.Abs(match.Metres-expected)<=1,"metres");
                Console.WriteLine("PASS atlas {0}m, expected {1:0}m",match.Metres,expected);
                using (var next=Mini(world,game.X+3,game.Y-3,214,25))
                {
                    var track=atlas.Search(MapFrame.Read(next), MapMatch.AtlasDiameter, p);
                    Check(track!=null && Math.Abs(track.X-game.X-3)<=1,"tracking");
                }
                using (var blank=new Bitmap(160,160))
                    Check(atlas.Search(MapFrame.Read(blank), MapMatch.AtlasDiameter, p)==null,"blank rejection");
                // A slow whole-map scan must only warm the tracker. Assert the
                // result on the next fresh frame, including on slower 32-bit PCs.
                nav.Match(local,video,atlas,nav.Timestamp - Navigator.MaxFixAge - 1);
                Check(!nav.Active,"expired whole-map search");
                var fresh = MapFrame.Read(b);
                nav.Observe(local,fresh);
                nav.Match(local,fresh,atlas);
                Check(nav.Status.Contains("提瓦特"),"global position in radar");
            }
        }

        static void TestRegistration(string path)
        {
            var atlas=new TeyvatAtlas(path);
            TeyvatAtlas.Fix last=null;
            double total=0,worst=0,lastX=0,lastY=0;
            double[] diameters={89.17,74.54,98.83,81.62};
            const int count=32;
            using(var world=new Bitmap(path))
            for(int i=0;i<count;i++)
            {
                // Several steady frames, changes of zoom and one abrupt cut.
                double x=(i<16 ? 128.33 : 357.05)+.61*i;
                double y=(i<16 ? 242.18 : 402.75)-.28*i;
                double diameter=diameters[i/8];
                using(var image=Mini(world,x,y,i%2==0 ? 214 : 110,37*i,diameter,true))
                {
                    var fix=atlas.Search(MapFrame.Read(image),MapMatch.AtlasDiameter,last,true);
                    Check(fix!=null,"reacquire frame "+i);
                    double error=4*Math.Sqrt(Math.Pow(fix.WorldX-x,2)+Math.Pow(fix.WorldY-y,2));
                    Check(Math.Abs(fix.diameter-diameter)<1,"zoom "+i);
                    if(last!=null)
                    {
                        var match=MapMatch.FromAtlas(fix.WorldX-last.WorldX,fix.WorldY-last.WorldY);
                        double distance=4*Math.Sqrt(Math.Pow(x-lastX,2)+Math.Pow(y-lastY,2));
                        Check(Math.Abs(match.Metres-distance)<=1,"distance "+i);
                    }
                    worst=Math.Max(worst,error);
                    total+=error;
                    last=fix;
                    lastX=x;
                    lastY=y;
                }
            }
            Check(worst<1,"subpixel registration");
            Console.WriteLine("PASS atlas {0} synthetic frames, mean {1:0.00}m, max {2:0.00}m",count,total/count,worst);
        }

        public static void Run()
        {
            string path=Path.Combine(Path.GetTempPath(),"gg-atlas-"+Guid.NewGuid().ToString("N")+".png");
            try
            {
                using (var world=new Bitmap(512,512))
                using (var g=Graphics.FromImage(world))
                {
                    var rand=new Random(23);
                    g.Clear(Color.Gray);
                    for(int i=0;i<3200;i++)
                    {
                        int l=rand.Next(32,181);
                        using(var brush = new SolidBrush(Color.FromArgb(l,l,l)))
                            g.FillEllipse(brush,rand.Next(512),rand.Next(512),rand.Next(4,32),rand.Next(5,29));
                    }
                    world.Save(path,ImageFormat.Png);
                }
                TestPair(path,new Point(120,240),new Point(360,420));
                TestRegistration(path);
                Check(MapMatch.FromAtlas(3,4).Metres==20,"coordinate units");
            }
            finally { if(File.Exists(path)) File.Delete(path); }

            // Optional known coordinates apply only to the local 22 by 19 edition.
            string local = TeyvatAtlas.Discover(null);
            if (!String.IsNullOrEmpty(local) && new FileInfo(local).Length==4677993)
                TestPair(local,new Point(4414,2618),new Point(1765,2288));
        }
    }
}
