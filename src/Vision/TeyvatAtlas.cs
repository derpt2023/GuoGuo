using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace GuoGuo
{
    // North-up gray Teyvat tiles. One pixel in the 256 atlas is four world units.
    // Use a two-stage gradient match, so changes in brightness, camera fan and map
    // decorations don't require identical RGB values in the stream and game.
    internal sealed partial class TeyvatAtlas
    {
        public const string FileName = "Teyvat_0_256.png";
        const int Step = 4;
        readonly byte[] gray, small;
        readonly int width, height, columns, rows;
        readonly int[] candidates;
        public static string Discover(string configured)
        {
            if (!String.IsNullOrWhiteSpace(configured) && File.Exists(configured)) return configured;
            var roots = new List<string> { AppDomain.CurrentDomain.BaseDirectory,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BetterGI"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"BetterGI") };
            foreach (var drive in DriveInfo.GetDrives())
                if (drive.DriveType == DriveType.Fixed) roots.Add(Path.Combine(drive.Name, "BetterGI"));
            foreach (var root in roots)
            {
                string file = Path.Combine(root,"Assets","Map","Teyvat",FileName);
                if (File.Exists(file)) return file;
            }
            return "";
        }

        internal static void CheckSize(int width,int height)
        {
            if (width < 256 || height < 256 || width > 10000 || height > 10000 ||
                width % 256 != 0 || height % 256 != 0) throw new InvalidDataException("需要 256 图块的提瓦特全图");
        }

        public TeyvatAtlas(string path, Func<string,LayerBitmap> fallback=null) : this(path,(CitySheet)null)
        {
            readLayer=fallback;
        }

        TeyvatAtlas(string path, CitySheet sheet)
        {
            cities = sheet;
            if (sheet != null)
            {
                gray=sheet.Pixels; width=sheet.Width; height=sheet.Height;
            }
            else using (var bitmap = new Bitmap(path))
            {
                width = bitmap.Width; height = bitmap.Height;
                CheckSize(width,height);
                gray = new byte[width * height];
                var rect = new Rectangle(0,0,width,height);
                var data = bitmap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    byte[] line = new byte[width*4];
                    for (int y = 0; y < height; y++)
                    {
                        Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),line,0,line.Length);
                        for (int x = 0; x < width; x++) gray[y*width+x] = line[4*x+1];
                    }
                }
                finally { bitmap.UnlockBits(data); }
            }
            if (sheet == null)
            {
                directory=Path.GetDirectoryName(Path.GetFullPath(path));
                cityAtlas=new Lazy<TeyvatAtlas>(() => LoadCities(directory));
            }
            columns = width / Step; rows = height / Step;
            small = new byte[columns * rows];
            for(int y=0;y<rows;y++)
            for(int x=0;x<columns;x++)
            {
                int sum=0, p=Step*(y*width+x);
                for(int k=0;k<Step;k++,p+=width) sum+=gray[p]+gray[p+1]+gray[p+2]+gray[p+3];
                small[y*columns+x]=(byte)(sum/16);
            }
            // Skip ocean and empty tiles; keep a margin for the entire sample pattern.
            var list = new List<int>();
            for(int y=15;y<rows-15;y++)
            for(int x=15;x<columns-15;x++)
            {
                int p=y*columns+x;
                int middle=small[p];
                if(Math.Abs(small[p-4]-middle)+Math.Abs(small[p+4]-middle)+
                   Math.Abs(small[p-4*columns]-middle)+Math.Abs(small[p+4*columns]-middle)>8)
                    list.Add(p);
            }
            candidates = list.ToArray();
        }

        internal sealed class Fix
        {
            public int X, Y;
            public double Score, Scale = 1;
            public string FloorId;
            public bool IsFloor { get { return FloorId != null; } }
            public double WorldX { get { return preciseX; } }
            public double WorldY { get { return preciseY; } }
            internal double preciseX, preciseY, diameter;
            internal int cityX, cityY;
            internal TeyvatAtlas layer;
            public override string ToString() { return X+","+Y+" "+Score.ToString("0.000"); }
        }

        struct Sample
        {
            public int Offset, X, Y;
        }

        sealed class Pattern
        {
            public Sample[] Points;
            public int Power;
            public int Delta, Row;
        }

        static Pattern Make(MapFrame map, double diameter, int step, int width)
        {
            var points = new List<Sample>();
            int power = 0;
            double pitch = MapFrame.Size * step / diameter;
            int d = step == Step ? 1 : 2;
            int radius = (int)(diameter * .394 / step);
            for (int y = -radius; y <= radius; y += step == Step ? 1 : 3)
            for (int x = -radius; x <= radius; x += step == Step ? 1 : 3)
            {
                int r2 = x*x+y*y;
                if (r2 > radius*radius || r2 < radius*radius*.066) continue;
                int a = map.Light(x*pitch - d*pitch,y*pitch,step);
                int b = map.Light(x*pitch + d*pitch,y*pitch,step);
                int c = map.Light(x*pitch,y*pitch - d*pitch,step);
                int e = map.Light(x*pitch,y*pitch + d*pitch,step);
                if (a<0 || b<0 || c<0 || e<0) continue;
                int dx=Clip(b-a), dy=Clip(e-c);
                if (dx*dx+dy*dy<21) continue;
                points.Add(new Sample { Offset=y*width+x, X=dx, Y=dy });
                power += dx*dx+dy*dy;
            }
            return new Pattern { Points=points.ToArray(), Power=power, Delta=d, Row=width*d };
        }

        static int Clip(int a) { return a < -22 ? -22 : a > 22 ? 22 : a; }

        static double Score(byte[] data, int p, Pattern pattern)
        {
            var points = pattern.Points;
            int dx=pattern.Delta, dy=pattern.Row, dot=0, power=0;
            for(int i=0; i<points.Length; i++)
            {
                int k = p + points[i].Offset;
                int x=Clip(data[k+dx]-data[k-dx]), y=Clip(data[k+dy]-data[k-dy]);
                power += x*x+y*y;
                dot += x*points[i].X+y*points[i].Y;
            }
            return power < 800 || dot <= 0 ? 0 : dot / Math.Sqrt((double)power*pattern.Power);
        }

        Fix Refine(Pattern fine, int x, int y, int range)
        {
            var best = new Fix();
            for (int i = Math.Max(56, y-range); i <= Math.Min(height-57,y+range); i++)
            for (int j = Math.Max(56, x-range); j <= Math.Min(width-57,x+range); j++)
            {
                double score=Score(gray,i*width+j,fine);
                if (score>best.Score) { best.X=j; best.Y=i; best.Score=score; }
            }
            return best;
        }

        internal Fix Search(MapFrame map,double diameter,Fix previous,bool edited=false,Fix reference=null)
        {
            if(map==null || !(diameter>=45 && diameter<=124)) return null;
            Fix found=Locate(map,diameter,previous,edited,reference);
            if(found!=null)
            {
                if(edited) recentGuide=found;
                else recentGame=found;
            }
            return found;
        }

        Fix Locate(MapFrame map,double diameter,Fix previous,bool edited,Fix reference)
        {
            bool cityFirst=previous!=null ? previous.Scale>1 && !previous.IsFloor : edited && cityAtlas.IsValueCreated;
            if(previous!=null && previous.diameter>=45 && previous.diameter<=124)
            {
                // Only seed the local search with the last fix. Re-estimate
                // absolute position and zoom from this frame, never integrate
                // deltas. A lost lock restarts at the nominal HUD diameter.
                var layer=previous.layer ?? this;
                Fix track=layer.Track(map,previous,previous.diameter);
                if(track==null && edited)
                    track=layer.Track(map,previous,previous.diameter*.94) ??
                        layer.Track(map,previous,previous.diameter*1.06);
                if(track!=null && track.diameter>=diameter*(edited ? .68 : .91) &&
                    track.diameter<=diameter*(edited ? 1.24 : 1.09)) return track;
            }
            // Underground maps have their own scale and terrain. Decode the
            // nearby floors only on loss of lock, and reuse that sheet while
            // crossing the entrance or waiting through a transition animation.
            Fix origin=previous ?? reference ?? (edited ? recentGuide ?? recentGame : recentGame ?? recentGuide);
            if(origin!=null)
            {
                if(nearbyOrigin==null || Math.Abs(origin.WorldX-nearbyOrigin.WorldX)>12 ||
                    Math.Abs(origin.WorldY-nearbyOrigin.WorldY)>12)
                {
                    nearby=LoadCities(directory,origin);
                    nearbyOrigin=origin;
                }
                if(nearby!=null)
                {
                    Fix floor=nearby.MatchLayer(map,diameter,edited);
                    if(floor!=null) return floor;
                }
            }
            if(cityFirst && cityAtlas.Value!=null)
            {
                Fix city=cityAtlas.Value.MatchLayer(map,diameter,edited);
                if(city!=null) return city;
            }
            Fix world=MatchLayer(map,diameter,edited);
            if(world!=null || cityFirst || cityAtlas.Value==null) return world;
            return cityAtlas.Value.MatchLayer(map,diameter,edited);
        }

        Fix Track(MapFrame map,Fix previous,double pitch)
        {
            if(pitch<45 || pitch>124) return null;
            var fine=Make(map,pitch,1,width);
            if(fine.Points.Length<32 || fine.Power<3500) return null;
            Fix tracked=cities==null ? Refine(fine,previous.X,previous.Y,12)
                : Refine(fine,previous.cityX,previous.cityY,16);
            if(tracked.Score<=.44) return null;
            Fix fix=Register(map,tracked,pitch);
            return cities==null ? fix : CityPosition(fix);
        }

        // A close-up, a clipped rim or a padded guide can all change the
        // apparent map diameter. Share each coarse scan across nearby scales.
        static readonly double[] GuideScales={1,.86,1.14,.74};
        static readonly double[] PeakScales={1,.95,1.05};

        Fix MatchLayer(MapFrame map,double diameter,bool edited)
        {
            for(int i=0;i<(edited ? GuideScales.Length : 1);i++)
            {
                double anchor=diameter*GuideScales[i];
                if(anchor<45 || anchor>124) continue;
                var peaks=FindPeaks(map,anchor);
                if(peaks==null || peaks.Count==0) continue;
                for(int j=0;j<(edited ? PeakScales.Length : 1);j++)
                {
                    double pitch=anchor*PeakScales[j];
                    if(pitch<45 || pitch>124) continue;
                    Fix best=BestPeak(map,peaks,pitch);
                    if(best==null) continue;
                    Fix fix=Register(map,best,pitch);
                    if(cities!=null) fix=CityPosition(fix);
                    if(fix!=null) return fix;
                }
            }
            return null;
        }

        List<Fix> FindPeaks(MapFrame map,double diameter)
        {
            var coarse=Make(map,diameter,Step,columns);
            if(coarse.Points.Length < 20 || coarse.Power < 2500) return null;
            var peaks = new List<Fix>();
            const int bands=4;
            Parallel.For(0,bands, new ParallelOptions { MaxDegreeOfParallelism=3 }, band =>
            {
                var top = new List<Fix>();
                for(int i=candidates.Length*band/bands; i<candidates.Length*(band+1)/bands; i++)
                {
                    int p=candidates[i];
                    double score=Score(small,p,coarse);
                    if(score < .18 || (top.Count==28 && score<=top[27].Score)) continue;
                    var hit=new Fix { X=(p%columns)*Step+2,Y=(p/columns)*Step+2,Score=score };
                    int n=0;
                    while(n<top.Count && top[n].Score>score)n++;
                    top.Insert(n,hit);
                    if (top.Count>28) top.RemoveAt(28);
                }
                lock(peaks) peaks.AddRange(top);
            });
            return peaks;
        }

        Fix BestPeak(MapFrame map,List<Fix> peaks,double diameter)
        {
            var fine=Make(map,diameter,1,width);
            if(fine.Points.Length<32 || fine.Power<3500) return null;
            Fix best=null;
            double rival=0;
            foreach(var peak in peaks)
            {
                Fix f=Refine(fine,peak.X,peak.Y,3);
                if(best==null || f.Score>best.Score)
                {
                    if(best!=null && Far(best,f)) rival=Math.Max(rival,best.Score);
                    best=f;
                }
                else if(Far(best,f)) rival=Math.Max(rival,f.Score);
            }
            if (best==null || best.Score<.40 || best.Score-rival<.065) return null;
            return best;
        }
        static bool Far(Fix a, Fix b) { return Math.Abs(a.X-b.X)>8 || Math.Abs(a.Y-b.Y)>8; }
    }
}
