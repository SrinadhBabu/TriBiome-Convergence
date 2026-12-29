using UnityEngine;
namespace TriBiomeConvergence
{
    public sealed class PreviewControls : MonoBehaviour
    {
        internal bool OtherMap, Waiting, OptIn;
#if FULL_MAP
        internal bool Connect,Connected,Plant,Planted; internal int Channel=2; internal bool Native; internal bool Preview, Warm, Request, Check, Ready;
#else
        internal bool Connect,Connected,Plant,Planted; internal int Channel=2; internal bool Native; internal bool Preview, Warm;
#endif
        internal bool RefreshLinks; internal string Report="";
        internal string Status="", Links="", Build="", Species="";
        internal static bool Celsius, HideBadge, Quiet;
        internal static int Density=1;
        internal int Endpoints=-1;
        internal bool RepaintBorder;
        internal string Border="Waiting for terrain";
        internal static bool Economy=true,ShowMeter;
        internal static float FrameMs;
        int frames;
        float elapsed;
        string meter="Measuring frame time";
        void Update(){
            elapsed+=Time.unscaledDeltaTime;frames++;
            if(elapsed<1)return;
            FrameMs=1000*elapsed/frames;
            meter=(frames/elapsed).ToString("F0")+" FPS     "+FrameMs.ToString("F1")+" ms";
            frames=0;elapsed=0;
        }
        static readonly string[] routes={"Road","Rail","Ship","Air","Power","Pipe"};
        static readonly Color ice=new Color(.60f,.84f,1),gold=new Color(1,.76f,.44f);
        static readonly Color card=new Color(.085f,.15f,.20f);
        internal static string TempLabel(Biome b){
            int f=SkyControl.Fahrenheit(b);
            return Celsius?Mathf.RoundToInt((f-32)*5f/9f)+"\u00b0C":f+"\u00b0F";
        }
#if FULL_MAP
        private bool panel, armed, motion=true; float opened;
#else
        private bool panel, motion=true; float opened;
#endif
        Texture2D[] art=new Texture2D[3];
        Texture2D Landscape(int id,Color tint){
            if(art[id]!=null)return art[id];
            var tex=new Texture2D(148,112,TextureFormat.RGBA32,false,true);
            for(int x=0;x<148;x++){
                float u=x/148f;
                float hill=id==0?87-130*Mathf.Abs(u-.53f):id==1?37+16*Mathf.Sin(6*u):40+19*Mathf.Sin(5*u-2);
                float front=id==0?56-100*Mathf.Abs(u-.22f):id==1?24+10*Mathf.Cos(7*u):24+12*Mathf.Sin(5*u+.6f);
                for(int y=0;y<112;y++){
                    Color c=Color.Lerp(card,tint,.18f+.35f*y/112f);
                    if((x-111)*(x-111)+(y-84)*(y-84)<135)c=Color.Lerp(tint,Color.white,.65f);
                    if(y<hill)c=id==0 && y>61+6*Mathf.Sin(14*u)?Color.white:tint;
                    if(y<front)c=Color.Lerp(card,tint,.58f);
                    if(id==1 && y<34+Mathf.Max(0,22-3*Mathf.Abs(x%29-14)))c=Color.Lerp(card,tint,.27f);
                    tex.SetPixel(x,y,c);
                }
            }
            tex.Apply(false,true);return art[id]=tex;
        }
        void OnDestroy(){foreach(var t in art)if(t!=null)Destroy(t);}
#if FULL_MAP
        private string confirm="";
#endif
        private void OnGUI()
        {
            if(!Mod.Active) return;
            var ev=Event.current;
            if(ev.type==EventType.KeyDown && ev.keyCode==KeyCode.F8)
            {
#if FULL_MAP
                panel=!panel; opened=Time.unscaledTime; armed=false; confirm=""; ev.Use();
#else
                panel=!panel; opened=Time.unscaledTime;  ev.Use();
#endif
            }
            if(Preview && ShowMeter && !panel && ev.type==EventType.Repaint)GUI.Box(new Rect(20,56,178,27),meter);
            if(!panel)
            {
                if (EditorTerrain.EditorReady() && GUI.Button(new Rect(380,80,145,30),"TriBiome  |  F8")) panel=true;
                return;
            }
            bool editor=EditorTerrain.EditorReady();
            float width=Mathf.Min(474,Screen.width-50),height=Mathf.Min(Screen.height-86,editor?664:555);
            float slide=motion?Mathf.SmoothStep(1,0,(Time.unscaledTime-opened)/.22f):0;
            var box=new Rect(22-18*slide,58,width,height);
            Fill(new Rect(box.x+4,box.y+6,width,height),new Color(0,0,0,.25f));
            Fill(box,new Color(.045f,.085f,.12f,.98f));
            for(int n=0;n<3;n++)Fill(new Rect(box.x+n*width/3,box.y,width/3+1,3),n==0?ice:n==1?mint:gold);
            GUILayout.BeginArea(new Rect(box.x+20,box.y+16,width-40,height-28));
            GUILayout.BeginHorizontal();
            GUILayout.Label("TriBiome Convergence",Style(21,Color.white,true));
            GUILayout.FlexibleSpace();
            if(Button("Close   F8",88))panel=false;
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            if(Button("Weather",0,tab==0)){tab=0;scroll=Vector2.zero;GUIUtility.ExitGUI();}
            if(Button("Map",0,tab==1)){tab=1;RefreshLinks=true;scroll=Vector2.zero;GUIUtility.ExitGUI();}
            if(Button("Display",0,tab==3)){tab=3;scroll=Vector2.zero;GUIUtility.ExitGUI();}
            if(Button("Speed",0,tab==4)){tab=4;scroll=Vector2.zero;GUIUtility.ExitGUI();}
            if(editor && Button("Editor",0,tab==2)){tab=2;scroll=Vector2.zero;GUIUtility.ExitGUI();}
            GUILayout.EndHorizontal();
            GUILayout.Space(12);
            scroll=GUILayout.BeginScrollView(scroll);
            if(tab==0){
                Section(Preview?(SkyControl.Winter?"WINTER":SkyControl.Fall?"FALL":SkyControl.Summer?"SUMMER":"SPRING")+"    /    LOCAL WEATHER":"EFFECTS OFF");
                Row(0,"WEST","Alpine",Biome.Snow,ice);
                Row(1,"CENTER","Valley",Biome.Grass,mint);
                Row(2,"EAST","Desert",Biome.Desert,gold);
                if(Preview){
                    Section("FORECAST    /    GAME TIME");
                    Note("Alpine     "+SkyControl.AlpineTime);
                    Note("Valley     "+SkyControl.ValleyTime);
                    Note("Desert    "+SkyControl.DesertTime);
                    Note("Times update with the season. Temperatures estimated.");
                }
                GUILayout.Space(10);
                if(Preview && Button("Stop regional effects"))ResetPreview();
            if(OtherMap)Note("Official & custom maps   /   This session only");
            if(OtherMap && !Preview)Note("Applies regional weather and surfaces. Keeps existing elevations, networks and vegetation. Try on a copy before saving.");
            if(Waiting)Note("Checking terrain...");
            if(!Preview && !Waiting && Button(OtherMap?"Enable TriBiome on this map":"Enable on TriBiome terrain"))
            { OptIn=OtherMap;Native=Preview=Warm=true;Status="Starting terrain layers"; }
             } else if(tab==1){
                GUILayout.Label("LANDSCAPE",Style(13,mint,true));
                if(OtherMap)Note("Original landscape and connections retained.");
                else Note(Build==""?"No planting report for this session.":Build);
                if(Species!="")Note(Species);
                GUILayout.Space(12);
                GUILayout.Label("OUTSIDE CONNECTIONS",Style(13,mint,true));
                                if(Endpoints<0) Note(Report==""?"Refresh to check outside connections.":Report);
                else for(int i=0;i<6;i++){
                    bool ok=(Endpoints&(1<<i))!=0;
                    var r=GUILayoutUtility.GetRect(1,32,GUILayout.ExpandWidth(true));
                    if(i%2==0)Fill(r,r.Contains(Event.current.mousePosition)?new Color(.12f,.21f,.27f):card);
                    GUI.Label(new Rect(10,r.y,100,32),routes[i],Style(14,Color.white,true));
                    var s=Style(14,ok?mint:gold,true,TextAnchor.MiddleRight);
                    GUI.Label(new Rect(r.x,r.y,r.width-10,32),ok?"Detected":"Unconfirmed",s);
                }
                if(Links!="" && Endpoints<0)Note(Links);
                if(Preview && Button("Refresh connections")) RefreshLinks=true;
                Note("Endpoint detection does not measure traffic or flow.");
                GUILayout.Space(10);Section("OUTER TERRAIN");
                Note(Border);
                if(Preview && Button("Reapply biome edges")){RepaintBorder=true;Border="Refreshing world surface";}
                        } else if(tab==4){
                Section("FRAME TIME   /   LAST SECOND");
                GUILayout.Label(meter,Style(24,Color.white,true));
                var bar=GUILayoutUtility.GetRect(1,6,GUILayout.ExpandWidth(true));
                Fill(bar,card);
                if(FrameMs>0){bar.width*=Mathf.Clamp01(16.67f/FrameMs);Fill(bar,FrameMs<=17?mint:gold);}
                Note("60 FPS requires about 16.7 ms per frame. This measures the whole game.");
                GUILayout.Space(14);
                if(Button(ShowMeter?"Hide FPS during play":"Show FPS during play"))ShowMeter=!ShowMeter;
                GUILayout.Space(16);Section("MOD WORKLOAD");
                GUILayout.BeginHorizontal();
                if(Button("Performance",0,Economy))Economy=true;
                if(Button("Balanced",0,!Economy))Economy=false;
                GUILayout.EndHorizontal();
                Note(Economy?"Reuses road snow and haze, estimates terrain height and updates outfits less often.":"Uses terrain raycasts for cursor weather and updates clothing more frequently.");
                GUILayout.Space(10);
                Note("Particles    "+(Density==0?"Off":Density==2?"Light":"Seasonal"));
                if(Button("Adjust weather display")){tab=3;scroll=Vector2.zero;GUIUtility.ExitGUI();}
            } else if(tab==3){
                Section("TEMPERATURE");
                GUILayout.BeginHorizontal();
                if(Button("Fahrenheit",0,!Celsius))Celsius=false;
                if(Button("Celsius",0,Celsius))Celsius=true;
                GUILayout.EndHorizontal();
                GUILayout.Space(8);
                if(Button(HideBadge?"Show cursor weather":"Hide cursor weather"))HideBadge=!HideBadge;
                GUILayout.Space(18);Section("WEATHER PARTICLES");
                GUILayout.BeginHorizontal();
                if(Button("Off",0,Density==0))Density=0;
                if(Button("Light",0,Density==2))Density=2;
                if(Button("Seasonal",0,Density==1))Density=1;
                GUILayout.EndHorizontal();
                Note("Light halves native rain and snow strength. Summer dust uses haze only.");
                GUILayout.Space(16);Section("CHIRPER");
                if(Button(Quiet?"Enable weather posts":"Mute weather posts"))Quiet=!Quiet;
                GUILayout.Space(7);if(Button(motion?"Reduce menu motion":"Animate weather cards"))motion=!motion;
#if FULL_MAP
            } else if(editor && !Request && !Check)
#else
            } else if(editor)
#endif
            {
                if(Preview && !Planted && GUILayout.Button("Plant woodland and add resources  (permanent)")) {Plant=true;Planted=true;}
                if(Preview && !Connected && GUILayout.Button("Create outside connections  (permanent)")) {Connect=true;Connected=true;}
#if FULL_MAP
                if(!Ready)
                {
                    if(GUILayout.Button("Check terrain compatibility (no changes)"))
                    { Check=true; Status="Checking both textures and editor methods..."; }
                }
                else if(!armed)
                {
                    if(GUILayout.Button("Load terrain into a blank editor map...")) armed=true;
                }
                else
                {
                    GUILayout.Label("Replaces BOTH heightmaps. No undo. Use only a new, empty map. Type BLANK to confirm.");
                    confirm=GUILayout.TextField(confirm,5);
                    if(confirm=="BLANK" && GUILayout.Button("Replace terrain now"))
                    {
                        Ready=false; Request=true; armed=false; confirm=""; Status="Reading terrain...";
                    }
                    if(GUILayout.Button("Cancel")) { armed=false; confirm=""; }
                }
#endif
            }

            if(tab!=4 && tab!=3 && tab!=0 && Status!="" && Status!=Build && Status!=Links)Note(Status);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
        int tab;
        Vector2 scroll;
        static readonly Color mint=new Color(.39f,.9f,.75f);
        static void Fill(Rect r,Color c){var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
        static readonly System.Collections.Generic.Dictionary<int,GUIStyle> styles=new System.Collections.Generic.Dictionary<int,GUIStyle>();
        static GUIStyle Style(int size,Color c,bool bold=false,TextAnchor anchor=TextAnchor.MiddleLeft){
            int key=(size*257+(bold?1:0))*31+(int)anchor;
            key=key*397^c.GetHashCode();
            if(styles.TryGetValue(key,out var cached))return cached;
            var s=new GUIStyle(GUI.skin.label){fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,wordWrap=true,alignment=TextAnchor.MiddleLeft};
            s.normal.textColor=c;s.alignment=anchor;styles[key]=s;return s;
        }
        static void Note(string text){GUILayout.Space(6);GUILayout.Label(text,Style(15,new Color(.79f,.86f,.91f)));}
        static bool Button(string text,float width=0,bool active=false){
            var r=GUILayoutUtility.GetRect(1,35,width>0?GUILayout.Width(width):GUILayout.ExpandWidth(true));
            Fill(r,active?mint:r.Contains(Event.current.mousePosition)?new Color(.22f,.36f,.44f):new Color(.12f,.21f,.28f));
            var s=Style(14,active?Color.black:Color.white,true,TextAnchor.MiddleCenter);
            GUI.Label(r,text,s);return GUI.Button(r,"",GUIStyle.none);
        }
        static void Section(string text){GUILayout.Label(text,Style(13,mint,true));GUILayout.Space(5);}
        void Row(int id,string side,string name,Biome region,Color tint){
            var r=GUILayoutUtility.GetRect(1,76,GUILayout.ExpandWidth(true));
            Fill(r,r.Contains(Event.current.mousePosition)?new Color(.12f,.21f,.27f):card);
            GUI.DrawTexture(new Rect(r.x+8,r.y+8,80,60),Landscape(id,tint));
            if(Event.current.type==EventType.Repaint){
                Fill(new Rect(r.x,r.y,3,76),tint);
                float t=motion?Time.unscaledTime:0;
                bool rain=id==1 && SkyControl.Shower;
                bool dust=id==2 && SkyControl.Dust;
                bool storm=id==0 && SkyControl.Storm;
                if(Preview && motion){
                    if((id==0 && SkyControl.Snowing) || rain || dust){
                        for(int k=0;k<(storm||dust?26:SkyControl.Level*6);k++){
                            float x=Mathf.Repeat(k*.618f+t*(dust?1.2f:storm?.64f:.09f),1);
                            float y=Mathf.Repeat(k*.371f+t*(rain?1.65f:dust?.07f:storm?.95f:.48f),1);
                            Fill(new Rect(r.x+10+x*67,r.y+10+y*49,dust?8:2,rain?6:2),dust?gold:Color.white);
                        }
                    }else{
                        float d=15+3*Mathf.Sin(t*2);
                        Fill(new Rect(r.x+68-d/2,r.y+23-d/2,d,d),new Color(1,.94f,.68f,.18f));
                    }
                }
            }
            GUI.Label(new Rect(r.x+102,r.y+10,115,22),side,Style(12,tint,true));
            GUI.Label(new Rect(r.x+102,r.y+30,115,32),name,Style(21,Color.white,true));
            var temp=Style(21,tint,true,TextAnchor.MiddleRight);
            var info=Style(14,Color.white,false,TextAnchor.MiddleRight);
            GUI.Label(new Rect(r.xMax-178,r.y+8,162,32),Preview?TempLabel(region):"--",temp);
            GUI.Label(new Rect(r.xMax-178,r.y+38,162,26),Preview?SkyControl.Weather(region):"Off",info);
            GUILayout.Space(7);
        }
        internal void ResetPreview()
        {
#if FULL_MAP
            OptIn=false;RepaintBorder=false;Border="Waiting for terrain";Endpoints=-1;tab=0;Report="";RefreshLinks=Connect=Plant=Native=Preview=Warm=Request=Check=Ready=panel=armed=false; confirm=""; Status=Build=Links=Species="";
#else
            OptIn=false;RepaintBorder=false;Border="Waiting for terrain";Endpoints=-1;tab=0;Report="";RefreshLinks=Connect=Plant=Native=Preview=Warm=panel=false; Status=Build=Links=Species="";
#endif
        }
    }
}



























