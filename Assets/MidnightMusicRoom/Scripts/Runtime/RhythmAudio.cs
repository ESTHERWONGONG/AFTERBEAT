using UnityEngine;
namespace MidnightMusicRoom
{
    public class RhythmAudio : MonoBehaviour
    {
        public AudioSource Music { get; private set; }
        AudioSource effects;
        AudioSource wallKnock;
        AudioClip hit,jump,success,fail;
        AudioClip placeholder;
        float placeholderBpm;
        double scheduledStart,remainingLead;
        bool pausedBeforeStart;
        public float SfxGain=.45f;
        public void Initialize()
        {
            Music=gameObject.AddComponent<AudioSource>(); Music.playOnAwake=false;
            effects=gameObject.AddComponent<AudioSource>(); effects.playOnAwake=false;
            hit=Tone("Mallet",.13f,180,65);
            jump=Tone("Jump",.16f,380,760);
            success=Tone("Success",.5f,523,1046);
            fail=Tone("Fail",.4f,220,65);
        }
        public void StartTrack(MusicTrack track,double origin)
        {
            Music.Stop();
            PrepareTrack(track);
            Music.clip=track.clip!=null?track.clip:placeholder;
            Music.loop=track.clip==null;
            Music.volume=track.musicGain;
            Music.PlayScheduled(origin);
            scheduledStart=origin;
        }
        public void PrepareTrack(MusicTrack track)
        {
            if(track.clip==null && (placeholder==null || placeholderBpm!=track.bpm))
            {if(placeholder!=null)Destroy(placeholder);placeholder=MakePlaceholder(track.bpm);placeholderBpm=track.bpm;}
        }
        public void Pause(bool paused)
        {
            if(paused)
            {
                remainingLead=scheduledStart-AudioSettings.dspTime;pausedBeforeStart=remainingLead>0;
                if(pausedBeforeStart)Music.Stop();else Music.Pause();
            }
            else if(pausedBeforeStart){scheduledStart=AudioSettings.dspTime+remainingLead;Music.PlayScheduled(scheduledStart);pausedBeforeStart=false;}
            else Music.UnPause();
        }
        void OnDestroy(){foreach(var c in new[]{hit,jump,success,fail,placeholder})if(c!=null)Destroy(c);}
        public void Hit(){ effects.PlayOneShot(hit,SfxGain); }
        public void KnockAt(Vector3 position)
        {
            if(wallKnock==null)
            {
                var source=new GameObject("WallKnock_SpatialPlaceholder");source.transform.SetParent(transform,false);
                wallKnock=source.AddComponent<AudioSource>();wallKnock.playOnAwake=false;
                wallKnock.spatialBlend=1;wallKnock.rolloffMode=AudioRolloffMode.Linear;
                wallKnock.minDistance=2;wallKnock.maxDistance=18;
            }
            wallKnock.transform.position=position;wallKnock.PlayOneShot(hit,SfxGain*.8f);
        }
        public void Jump(){ effects.PlayOneShot(jump,SfxGain*.5f); }
        public void Win(){ effects.PlayOneShot(success,SfxGain); }
        public void Lose(){ effects.PlayOneShot(fail,SfxGain); }
        static AudioClip Tone(string name,float duration,float from,float to)
        {
            const int rate=44100;
            var samples=new float[Mathf.CeilToInt(duration*rate)];
            double phase=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=(float)i/rate, p=t/duration;
                phase+=2*System.Math.PI*Mathf.Lerp(from,to,p)/rate;
                float env=Mathf.Min(1,t/.005f)*Mathf.Min(1,(duration-t)/.008f)*Mathf.Exp(-p*4);
                samples[i]=(float)System.Math.Sin(phase)*env*.6f;
            }
            var clip=AudioClip.Create(name,samples.Length,1,rate,false); clip.SetData(samples,0);return clip;
        }
        static AudioClip MakePlaceholder(float bpm)
        {
            const int rate=44100; double beat=60.0/bpm;
            int count=(int)System.Math.Round(beat*16*rate);
            var pcm=new float[count];
            int[] notes={0,7,12,3,0,7,10,3};
            for(int i=0;i<count;i++)
            {
                double t=(double)i/rate;
                int b=(int)(t/beat); double bt=t-b*beat;
                // Kick and wood tick establish every beat; a restrained minor arpeggio fills the room.
                double kick=System.Math.Sin(2*System.Math.PI*(52*bt+5*(1-System.Math.Exp(-bt*20))))*System.Math.Exp(-bt*26)*.42;
                double tick=System.Math.Sin(2*System.Math.PI*(b%4==0?1600:1050)*bt)*System.Math.Exp(-bt*85)*.2;
                double half=t%(beat*.5); int n=(int)(t/(beat*.5))%8;
                double hz=146.832*System.Math.Pow(2,notes[n]/12.0);
                double melody=System.Math.Sin(2*System.Math.PI*hz*half)*System.Math.Exp(-half*11)*.075;
                double env=System.Math.Min(1,bt/.005);
                pcm[i]=(float)((kick+tick)*env+melody*System.Math.Min(1,half/.005));
            }
            var clip=AudioClip.Create("100 BPM placeholder rhythm",count,1,rate,false);clip.SetData(pcm,0);return clip;
        }
    }
}
