namespace TriBiomeConvergence {
 public static class WeatherBudget {
    public static float Strength(bool rain,int level,bool storm,int density){
        float value=rain?(level==3?.9f:level==2?.55f:.2f):
            (level==3?(storm?1f:.88f):level==2?.61f:.24f);
        return density==0?0:density==2?value*.5f:value;
    }
    public static bool Rain(float date,int level){
        float phase=date*17+.61f;
        return phase-(int)phase<(level==3?.13f:level==2?.10f:.06f);
    }
    // Reproduce the daily forecast after a reload without storing save data.
    static float Draw(int day,int stream){
        unchecked{
            uint x=(uint)day*2654435761u+(uint)stream*2246822519u+733u;
            x^=x>>16;x*=0x7feb352du;x^=x>>15;x*=0x846ca68bu;x^=x>>16;
            return (x>>8)/16777216f;
        }
    }
    // 0 clear, 1 snowfall, 2 winter storm. Reserve dry gaps between windows.
    public static int Alpine(int day,float time,int level){
        int count=2+(int)(Draw(day,0)*2)+(level==3?1:0);
        float scaled=time*count;
        int slot=(int)scaled;
        float length=(level==3?.43f:level==2?.26f:.14f)+Draw(day,slot*3+1)*.16f;
        float start=.04f+Draw(day,slot*3+2)*(.92f-length);
        float elapsed=scaled-slot-start;
        if(elapsed<0 || elapsed>=length)return 0;
        return level==3 && Draw(day,slot*3+3)<.5f && elapsed>length*.2f && elapsed<length*.8f?2:1;
    }
    // Two separated spring showers each day, with deterministic times for the forecast.
    public static bool SpringRain(int day,float time){
        int slot=time<.5f?0:1;
        float start=slot*.5f+.04f+.34f*Draw(day,40+slot);
        float duration=.025f+.04f*Draw(day,42+slot);
        return time>=start && time<start+duration;
    }
    public static bool Sandstorm(float date,bool summer){
        float phase=date*21+.19f;
        return summer&&phase-(int)phase<.12f;
    }
 }
}



