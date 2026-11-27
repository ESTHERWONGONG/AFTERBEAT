using System;
namespace MidnightMusicRoom.Core
{
    /// <summary>
    /// Optional O-P-P pursuit branch. It records real connected attacks, then claims only the next
    /// actual Heavy Started event. It never moves a character, resolves damage or spends energy.
    /// A caller must separately validate the recorded live target and physical foot reach.
    /// </summary>
    public sealed class PursuitComboRecognizer
    {
        enum Prefix { None, OneLight, LightHeavy }
        Prefix prefix;
        long lastContactId=-1,lastStartedId=-1;
        int lastContactBeat=-1,targetId;
        public bool Ready=>prefix==Prefix.LightHeavy;
        public int TargetId=>Ready?targetId:0;
        public int LastConnectedBeat=>lastContactBeat;
        public const int MaximumGapBeats=2;
        public void Reset(){prefix=Prefix.None;lastContactId=lastStartedId=-1;lastContactBeat=-1;targetId=0;}
        void ClearPrefix(){prefix=Prefix.None;targetId=0;}
        public bool Begin(long planId,RhythmAttackKind kind,int startBeat,out int pursuitTarget)
        {
            pursuitTarget=0;
            if(planId<=lastStartedId)return false; // A repeated callback cannot claim a second move.
            lastStartedId=planId;
            if(lastContactBeat>=0&&(startBeat<lastContactBeat||startBeat>lastContactBeat+MaximumGapBeats))ClearPrefix();
            bool claim=kind==RhythmAttackKind.Heavy&&prefix==Prefix.LightHeavy;
            if(claim){pursuitTarget=targetId;ClearPrefix();return true;}
            // A new light interrupts OP eligibility. The light can establish a fresh O on contact.
            if(kind==RhythmAttackKind.Light)ClearPrefix();
            return false;
        }
        public void Contact(long planId,RhythmAttackKind kind,int sequenceStep,bool finisher,int contactBeat,
            int connectedTargetId,bool targetAliveAfterContact,bool pursuitVariant=false)
        {
            if(planId==lastContactId)return; // One physical hit, not each VFX callback or collider.
            if(lastContactId>=0&&planId<lastContactId)return; // Ignore an old completed plan arriving late.
            lastContactId=planId;
            if(pursuitVariant||connectedTargetId==0||!targetAliveAfterContact){ClearPrefix();lastContactBeat=contactBeat;return;}
            bool timely=lastContactBeat>=0&&contactBeat>=lastContactBeat&&contactBeat<=lastContactBeat+MaximumGapBeats;
            if(kind==RhythmAttackKind.Heavy)
            {
                // An OOP linked finisher is not the OP prefix of this separate branch.
                bool op=prefix==Prefix.OneLight&&timely&&targetId==connectedTargetId&&!finisher&&sequenceStep==1;
                prefix=op?Prefix.LightHeavy:Prefix.None;targetId=op?connectedTargetId:0;
            }
            else
            {
                bool single=sequenceStep==1&&!finisher;
                prefix=single?Prefix.OneLight:Prefix.None;targetId=single?connectedTargetId:0;
            }
            lastContactBeat=contactBeat;
        }
        public void Cancel(){ClearPrefix();}
    }
}
