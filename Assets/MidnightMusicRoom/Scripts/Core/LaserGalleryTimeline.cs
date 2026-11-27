using System;
namespace MidnightMusicRoom.Core
{
    /// <summary>Compatibility name retained. Paired physical column gates. Observe, then walk on the music downbeat; never a key-timing damage test.</summary>
    public sealed class LaserGalleryTimeline
    {
        public const float MinX=-1.8f,MaxX=1.8f,LaneWidth=1.2f;
        public const float FloorY=.36f,HeadHalfX=.30f,HeadHalfY=.65f,HeadHalfZ=.38f;
        // Two opposing clappers meet at the centre. The same measured boxes drive art, colliders and damage.
        public const float RestX=1.50f,FullX=.30f,HeadY=FloorY+.92f;
        public const float ObserveDistance=1.10f,ClearMargin=.04f;
        // At 100 BPM: 1.41s clear after downbeat; 0.18s closing, 0.54s fully shut, 0.18s pre-opening.
        // From the marked line the whole .22m capsule clears in .631s at 2.8m/s.
        // This leaves .18s input/reaction + two 32fps frames and ample transit margin.
        public const float OpenAt=0f,OpenEnd=0f,CloseAt=2.35f,CloseEnd=2.65f;
        public const float PreOpenAt=3.55f,PreOpenEnd=3.85f;
        public const float ExtendEnd=.25f,RetractEnd=.18f;
        public const int StationCount=3;
        public int StartBeat {get;private set;}=-1;
        public int LastDamagedCycle {get;private set;}=-1;
        readonly int[] lastDamage={-1,-1,-1};
        public void Reset(){StartBeat=-1;LastDamagedCycle=-1;for(int i=0;i<StationCount;i++)lastDamage[i]=-1;}
        public void BeginAfterCamera(int currentBeat){Reset();StartBeat=(Math.Max(0,currentBeat)/4+1)*4;}
        public static int StationForCycle(int cycle)=>Math.Max(0,cycle)%StationCount;
        public static float StationZ(int station)=>25.2f+3.36f*Math.Max(0,Math.Min(2,station));
        public static int Offset(int station)=>0; // All overlaps mean actual bar beat 1, not a hidden local offset.
        public static int PushSign(int station)=>station%2==0?1:-1;
        public static int SafeLaneForCycle(int cycle)=>1;
        public static float LaneCenter(int lane)=>MinX+LaneWidth*(Math.Max(0,Math.Min(2,lane))+.5f);
        public struct Frame
        {
            public bool ready;public int cycle,step,safeLane,station;public float phase;
            public bool stopped;public float stopExtension;
            public bool physicalPose;public float physicalExtension;
            public float BeatPosition=>step+phase;
            public int Station=>station;
            public bool Sweeping=>ready&&BeatPosition>=CloseAt&&BeatPosition<CloseEnd;
            public bool Opening=>ready&&BeatPosition>=PreOpenAt&&BeatPosition<PreOpenEnd;
            public bool Open=>ready&&(BeatPosition<CloseAt||BeatPosition>=PreOpenEnd);
            public float Extension=>physicalPose?physicalExtension:stopped?stopExtension:!ready?1:ExtensionAt(step,phase);
            public float ExtensionForStation(int s)=>s==station?Extension:1;
            public float Travel=>Extension;
            public float SweepZ=>StationZ(station);
            public float GapX=>0;
        }
        public Frame Sample(int beat,float phase,int station=0)
        {
            int relative=beat-StartBeat-Offset(station);
            if(StartBeat<0||relative< -2)return new Frame{station=station,cycle=-1,step=-1,safeLane=1};
            int cycle=(int)Math.Floor(relative/4.0),step=relative-cycle*4;
            return new Frame{ready=true,station=station,cycle=cycle,step=step,safeLane=1,phase=Clamp01(phase),stopped=cycle<0&&step+Clamp01(phase)<PreOpenAt,stopExtension=1};
        }
        public static float ExtensionAt(int step,float phase)
        {
            float q=step+Clamp01(phase);
            if(q<CloseAt)return 0;
            if(q<CloseEnd)return Clamp01((q-CloseAt)/(CloseEnd-CloseAt));
            if(q<PreOpenAt)return 1;
            if(q<PreOpenEnd)return 1-Clamp01((q-PreOpenAt)/(PreOpenEnd-PreOpenAt));
            return 0;
        }
        public bool CanDamage(int station,int cycle)=>cycle>=0&&cycle!=lastDamage[station];
        public void MarkDamage(int station,int cycle){lastDamage[station]=cycle;LastDamagedCycle=cycle;}
        public bool CanDamage(int cycle)=>CanDamage(0,cycle);
        public void MarkDamage(int cycle)=>MarkDamage(0,cycle);
        static float Clamp01(float x)=>Math.Max(0,Math.Min(1,x));
        /// <summary>World bounds shared by the metal body, its BoxCollider and the swept contact test.</summary>
        public struct Box
        {
            public float x,y,z,hx,hy,hz;
            public Box(float x,float y,float z,float hx,float hy,float hz){this.x=x;this.y=y;this.z=z;this.hx=hx;this.hy=hy;this.hz=hz;}
        }
        public static Box HeadBox(int station,float extension)=>HeadBox(station,extension,0);
        public static Box HeadBox(int station,float extension,int side)
        {
            float sign=side==0?1:-1,x=-sign*(RestX-(RestX-FullX)*Clamp01(extension));
            return new Box(x,HeadY,StationZ(station),HeadHalfX,HeadHalfY,HeadHalfZ);
        }
        public static Box ShaftBox(int station,float extension)=>ShaftBox(station,extension,0);
        public static Box ShaftBox(int station,float extension,int side)
        {
            var head=HeadBox(station,extension,side);float sign=side==0?1:-1,wall=-sign*1.8f,back=head.x-sign*HeadHalfX;
            return new Box((wall+back)*.5f,HeadY,head.z,Math.Max(.001f,Math.Abs(wall-back)*.5f),.13f,.13f);
        }
        public static float ClearZ(int station,float radius,float skin,int direction=1)
            =>StationZ(station)+Math.Sign(direction)*(HeadHalfZ+radius+skin+ClearMargin);
        public static float TransitSeconds(float speed,float radius,float skin,float forwardRatio=1)
            =>(ObserveDistance+HeadHalfZ+radius+skin+ClearMargin)/Math.Max(.1f,speed*Math.Max(.1f,forwardRatio));
        /// <summary>Exact swept vertical capsule vs a linearly moving/resizing box, including rounded corners.</summary>
        public static bool SweptCapsuleBox(float x0,float y0,float z0,float x1,float y1,float z1,
            float radius,float halfSegment,Box a,Box b,out float hitFraction)
        {
            // The capsule core is vertical: expand only Y by its half segment, then sweep a sphere.
            double[] d={x0-a.x,y0-a.y,z0-a.z},v={x1-b.x-d[0],y1-b.y-d[1],z1-b.z-d[2]};
            double[] h={a.hx,a.hy+halfSegment,a.hz},dh={b.hx-a.hx,b.hy-a.hy,b.hz-a.hz};
            double[] cuts=new double[8];int n=2;cuts[0]=0;cuts[1]=1;
            for(int axis=0;axis<3;axis++)for(int sign=-1;sign<=1;sign+=2)
            {
                double velocity=v[axis]-sign*dh[axis];if(Math.Abs(velocity)<1e-10)continue;
                double t=(sign*h[axis]-d[axis])/velocity;if(t>0&&t<1)cuts[n++]=t;
            }
            Array.Sort(cuts,0,n);double rr=radius*radius;
            for(int k=0;k<n-1;k++)
            {
                double lo=cuts[k],hi=cuts[k+1],mid=(lo+hi)*.5,aa=0,bb=0,cc=-rr;
                for(int axis=0;axis<3;axis++)
                {
                    double at=d[axis]+v[axis]*mid,extent=h[axis]+dh[axis]*mid;
                    int sign=at>extent?1:at<-extent?-1:0;if(sign==0)continue;
                    double q=sign*d[axis]-h[axis],s=sign*v[axis]-dh[axis];aa+=s*s;bb+=2*q*s;cc+=q*q;
                }
                if(aa*lo*lo+bb*lo+cc<=1e-9){hitFraction=(float)lo;return true;}
                if(aa<1e-12)
                {
                    if(bb<0){double t=-cc/bb;if(t>=lo&&t<=hi){hitFraction=(float)t;return true;}}
                    continue;
                }
                double disc=bb*bb-4*aa*cc;if(disc<0)continue;
                double root=(-bb-Math.Sqrt(disc))/(2*aa);
                if(root>=lo-1e-9&&root<=hi+1e-9){hitFraction=(float)Math.Max(lo,root);return true;}
            }
            hitFraction=1;return false;
        }
    }
}
