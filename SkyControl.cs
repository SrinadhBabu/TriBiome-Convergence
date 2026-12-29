using Game;
using Game.Simulation;
using UnityEngine;
namespace TriBiomeConvergence
{
    internal sealed class SkyControl
    {
        sealed class Override
        {
            OverridableProperty<float> owned;
            float before,applied;
            internal void Clear(OverridableProperty<float> value,float target=0)
            {
                if(owned==value){
                    if(owned!=null && owned.overrideState && owned.overrideValue==applied){
                        applied=target;owned.overrideValue=target;
                    }
                    return;
                }
                Release();
                if(value==null || value.overrideState) return;
                before=value.overrideValue;
                applied=target;value.overrideValue=target; value.overrideState=true; owned=value;
            }
            internal void Release()
            {
                if(owned!=null && owned.overrideState && owned.overrideValue==applied)
                { owned.overrideState=false; owned.overrideValue=before; }
                owned=null;
            }
        }
        readonly Override rain=new Override(), cloud=new Override();
        internal static bool Winter, Fall, Summer, Shower, Snowing, Storm, Dust;
        internal static bool Spring=>!Winter&&!Summer&&!Fall;
        internal static int Level=>Winter?3:Fall?2:1;
        internal static float Date, Daylight;
        internal static string Weather(Biome b){
            if(b==Biome.Snow)return !Snowing?"Clear":Storm?"Snowstorm":Winter?"Heavy snow":Fall?"Medium snow":Spring?"Spring flurries":"Light snow";
            if(b==Biome.Desert)return Dust?"Sandstorm":Summer?"Extreme sun":Fall?"Intense sun":Winter?"Strong sun":"Sunny";
            return !Shower?"Fair":Winter?"Heavy rain":Fall?"Medium rain":Spring?"Spring shower":"Light rain";
        }
        internal static int Fahrenheit(Biome b){
            float baseF=b==Biome.Snow?(Winter?9:Fall?23:Spring?27:30):b==Biome.Desert?(Summer?114:Fall?102:Winter?89:95):(Winter?44:Fall?61:Summer?78:66);
            return Mathf.RoundToInt(baseF+Mathf.Sin(Date*190)*((b==Biome.Snow)?1:4)-(b==Biome.Grass&&Shower?3:0));
        }
        readonly RegionalClouds regional=new RegionalClouds();
        internal static string AlpineTime="Checking snow", ValleyTime="Checking rain", DesertTime="Checking wind";
        int lastMinute=-1,lastDay,lastLevel;bool lastSummer;
        string Forecast(int region,int minute,int year,int days,float origin){
            string name=region==0?"Snow":region==1?"Rain":"Sandstorm";
            if(region==2&&Spring)return "Dry and sunny all spring";
            if(region==2&&!Summer)return "Sandstorms in summer only";
            bool active=region==0?Snowing:region==1?Shower:Dust;
            int start=active?minute:-1;
            string Stamp(int m){
                int h=m/60%24;
                return (m>=1440?"Next day ":"")+((h+11)%12+1)+":"+(m%60).ToString("00")+(h<12?" AM":" PM");
            }
            for(int m=minute+1;m<2880;m++){
                float date=origin+(m/1440f)/days;
                int shift=Mathf.FloorToInt(date);
                date-=shift;
                bool on=region==0?WeatherBudget.Alpine((year+shift)*10000+Mathf.FloorToInt(date*days),(m%1440)/1440f,Level)!=0:
                    region==1?(Spring?WeatherBudget.SpringRain((year+shift)*10000+Mathf.FloorToInt(date*days),(m%1440)/1440f):WeatherBudget.Rain(date,Level)):WeatherBudget.Sandstorm(date,Summer);
                if(on && start<0)start=m;
                if(!on && start>=0){
                    if(active)return name+" now    Ends "+Stamp(m);
                    if(start>=1440)return name+"    "+Stamp(start);
                    return name+"    "+Stamp(start)+" – "+Stamp(m);
                }
            }
            return start<0?name+"    None forecast":active?name+" ongoing":name+"    "+Stamp(start);
        }
        float next;
        internal void Apply(ClimateSystem climate,TimeSystem clock){
            if(climate==null||clock==null||Time.unscaledTime<next)return;
            next=Time.unscaledTime+.5f;
            rain.Clear(climate.precipitation);
            string s=(climate.currentSeasonName??"").ToLowerInvariant();
            Winter=s.Contains("winter");Summer=s.Contains("summer");Fall=s.Contains("autumn")||s.Contains("fall");
            Date=clock.normalizedDate;
            Daylight=Mathf.Clamp01(-Mathf.Cos(clock.normalizedTime*2*Mathf.PI));
            int day=clock.year*10000+Mathf.FloorToInt(Date*clock.daysPerYear);
            int alpine=WeatherBudget.Alpine(day,clock.normalizedTime,Level);
            Snowing=alpine!=0;Storm=alpine==2;
            Shower=Spring?WeatherBudget.SpringRain(day,clock.normalizedTime):WeatherBudget.Rain(Date,Level);
            Dust=WeatherBudget.Sandstorm(Date,Summer);
            float cover=Storm?1f:Level==3?.93f:Level==2?.64f:Spring?.48f:.35f;
            cloud.Clear(climate.cloudiness,regional.Apply(Snowing,Shower,cover)?cover:0);
            int minute=Mathf.FloorToInt(clock.normalizedTime*1440);
            int days=(int)clock.daysPerYear;
            if(days>0&&(day!=lastDay||minute!=lastMinute||Level!=lastLevel||Summer!=lastSummer)){
                lastDay=day;lastMinute=minute;lastLevel=Level;lastSummer=Summer;
                float origin=Date-clock.normalizedTime/days;
                AlpineTime=Forecast(0,minute,clock.year,days,origin);
                ValleyTime=Forecast(1,minute,clock.year,days,origin);
                DesertTime=Forecast(2,minute,clock.year,days,origin);
            }
        }
        internal void Release(){regional.Release();rain.Release();cloud.Release();next=0;Winter=Summer=Fall=Snowing=Storm=Shower=Dust=false;}
    }
}











