using System;
using MidnightMusicRoom.Core;

public static class BeatMusicBlendTests
{
    static int assertions;
    static void Check(bool value,string label){assertions++;if(!value)throw new Exception(label);}
    static void Near(double value,double expected,string label){Check(Math.Abs(value-expected)<1e-7,label+": "+value);}
    public static string RunAll()
    {
        assertions=0;
        var mix=new BeatMusicBlend();
        mix.Request(true,1.25);
        Check(mix.PendingBeat==4,"Combat waits for next bar");
        Near(mix.Tick(3.99),0,"No early mix change");
        Near(mix.Tick(4),0,"Fade begins without jump");
        Check(mix.LastTransitionBeat==4&&!mix.HasPending,"Correct transition boundary");
        Near(mix.Tick(6),.5,"One-bar fade midpoint");
        Near(mix.Tick(8),1,"Full combat after one bar");
        mix.Request(false,8.25);
        Check(mix.PendingBeat==12,"Clear encounter waits for bar");
        Near(mix.Tick(12),1,"Exit fade has no gain discontinuity");
        Near(mix.Tick(14),.5,"Exit midpoint");Near(mix.Tick(16),0,"Exploration restored");

        mix.Reset();mix.Request(true,1);mix.Request(false,2);
        Check(!mix.HasPending,"Brief encounter cancels pending escalation");
        Near(mix.Tick(20),0,"Cancelled escalation never flashes");
        mix.Request(true,20.2);mix.Tick(25);
        double held=mix.Value;
        for(int i=0;i<12;i++)Near(mix.Tick(25),held,"Pause freezes mix");
        mix.Request(false,25.1);
        Check(mix.PendingBeat==28,"Reversal waits for a later bar");
        Near(mix.Tick(28),1,"Original fade completes before reversal");
        Near(mix.Tick(30),.5,"Reversal remains smooth");
        Near(mix.Tick(100),0,"Large tick finishes pending change");

        mix.Reset();mix.Request(true,65.2);
        Check(mix.PendingBeat==68,"Audio-loop boundary does not restart musical bar count");
        Near(mix.Tick(72),1,"Post-loop encounter reaches combat");
        mix.Reset();
        Check(!mix.RequestedCombat&&!mix.HasPending&&mix.LastTransitionBeat==-1,"Restart clears encounter state");
        Near(mix.Tick(0),0,"Restart returns to exploration");
        bool bad=false;try{mix.Tick(double.NaN);}catch(ArgumentOutOfRangeException){bad=true;}
        Check(bad,"Invalid beat rejected");
        mix.Tick(2);bad=false;try{mix.Tick(1);}catch(ArgumentOutOfRangeException){bad=true;}
        Check(bad,"Clock rewind requires reset");
        return "PASS: beat-synced mix transitions; "+assertions+" assertions.";
    }
}
