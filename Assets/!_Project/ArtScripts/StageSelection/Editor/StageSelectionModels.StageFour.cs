using System;
using UnityEngine;

namespace CodingGame.Art.StageSelection.Editor
{
    // Stage 4 (data structures, map "큐 대기열 컨베이어") island options. Not part of Bake(): the user picks one first.
    // To ship option n: add its name/title/accent to Names/Titles/AccentNames, call BuildStageFour(n) from Bake(), then lay out four islands.
    public static partial class StageSelectionModels
    {
        public static readonly string[] StageFourTitles={"큐 물류 센터","스택 크레인 타워","팀 보드 작전실","트리 분류 센터","서버실"};
        public static string StageFourName(int option)=>"StageFourOption"+option;
        public static void BuildStageFour(int option)
        {
            Materials();
            Mat("MintFloor","C3E4DE");Mat("MintEdge","6C9EA2");Mat("Road","F4E2A2");
            Mat("CrateRed","E26A45");Mat("CrateSky","5EC1E4");Mat("CrateYellow","F3C24C");Mat("CrateGreen","7EA968");
            Mat("ServerFloor","F6F9FB");Mat("ServerEdge","7B90A3");Mat("CableTray","A6D2F0");Mat("CableBlue","3F78AD");Mat("ServerWhite","FFFFFF");
            Mat("ServerGrey","BFC9D2");Mat("ServerDark","2A3440");Mat("Amber","F0A63A");Mat("FloorSeam","C8D3DC");Mat("DiskSilver","A9B7C2");Mat("ScreenBlue","1E3347");
            foreach(var pair in new[]{('Q',"111|101|101|110|011"),('U',"101|101|101|101|111"),('N',"101|111|111|101|101"),('T',"111|010|010|010|010"),('A',"010|101|111|101|101"),
                ('C',"111|100|100|100|111"),('K',"101|101|110|101|101"),('P',"111|101|111|100|100"),('H',"101|101|111|101|101"),('M',"101|111|111|101|101"),('V',"101|101|101|101|010")})letters[pair.Item1]=pair.Item2.Split('|');
            try
            {
                if(option==5)Island(3,StageFourName(option),StageFourTitles[option-1],"VioletGlow","BDA2F1","ServerEdge","ServerFloor","CableTray","CableBlue","ServerWhite",ServerRoom);
                else
                {
                    Action theme=option==1?QueueCenter:option==2?StackTower:option==3?TeamBoard:(Action)TreeSorter;
                    Island(3,StageFourName(option),StageFourTitles[option-1],"VioletGlow","BDA2F1","MintEdge","MintFloor","Road","OrangeDark","Cream",()=>{QueueStrip();theme();});
                }
                UnityEditor.AssetDatabase.SaveAssets();
            }
            finally{foreach(var mesh in temporary)if(mesh&&!UnityEditor.EditorUtility.IsPersistent(mesh))UnityEngine.Object.DestroyImmediate(mesh);temporary.Clear();}
        }
        static readonly string[] crates={"CrateRed","CrateSky","CrateYellow","CrateGreen"};
        // Crates waiting in line on the front strip, between its arrows.
        static void QueueStrip(){for(int i=0;i<4;i++)Crate(new Vector3(-1.35f+i*.9f,.3f,-1.15f),.3f,crates[i]);}
        static void Crate(Vector3 bottom,float s,string m,float yaw=0)
        {
            var r=new Vector3(0,yaw,0);var q=Quaternion.Euler(r);var c=bottom+Vector3.up*s*.5f;
            Box(c,Vector3.one*s,m,r);
            foreach(float x in new[]{-.28f,.28f})Box(c+q*new Vector3(x*s,0,0),new Vector3(s*.13f,s*1.03f,s*1.03f),"Cream",r,false);
            Box(c+q*new Vector3(0,s*.05f,-s*.515f),new Vector3(s*.3f,s*.2f,.01f),"Paper",r,false);
        }
        // A raised belt from a to b (floor points) at height y.
        static void Conveyor(Vector3 a,Vector3 b,float y,float w)
        {
            var d=b-a;float len=d.magnitude;var r=new Vector3(0,-Mathf.Atan2(d.z,d.x)*Mathf.Rad2Deg,0);var q=Quaternion.Euler(r);var c=(a+b)*.5f;
            Box(new Vector3(c.x,y-.07f,c.z),new Vector3(len,.14f,w),"Slate",r);
            Box(new Vector3(c.x,y+.005f,c.z),new Vector3(len,.03f,w*.8f),"Belt",r,false);
            for(float t=.07f;t<len;t+=.15f)Box(new Vector3(a.x,y+.022f,a.z)+q*new Vector3(t,0,0),new Vector3(.025f,.01f,w*.76f),"Ink",r,false);
            foreach(float side in new[]{-1f,1f})
            {
                Box(new Vector3(c.x,y+.04f,c.z)+q*new Vector3(0,0,side*w*.46f),new Vector3(len,.06f,.06f),"Blue",r);
                for(float t=.25f;t<len;t+=.8f){var p=new Vector3(a.x,0,a.z)+q*new Vector3(t,0,side*w*.36f);Cyl(new Vector3(p.x,(y-.14f+.265f)*.5f,p.z),.04f,y-.14f-.265f,"Ink");}
            }
        }
        static void Turn(Vector3 p,float y,float w){Cyl(new Vector3(p.x,y-.07f,p.z),w*.55f,.14f,"Slate");Cyl(new Vector3(p.x,y+.005f,p.z),w*.44f,.03f,"Belt");Cyl(new Vector3(p.x,(y-.14f+.265f)*.5f,p.z),.07f,y-.14f-.265f,"Ink");}
        static void Sign(string text,Vector3 p,float width,float pixel)
        {
            Box(p,new Vector3(width,pixel*9,.08f),"Ink");Box(p+new Vector3(0,-pixel*4.2f,-.03f),new Vector3(width*.94f,.03f,.03f),"VioletGlow",default,false);
            Glyph(text,p+new Vector3(0,pixel*.6f,-.045f),pixel,"VioletGlow");
        }

        // 1: the map's winding queue as a raised S-belt, crates enqueued at the tower and dequeued at the terminal.
        static void QueueCenter()
        {
            const float y=.62f,w=.46f;var rows=new[]{1.75f,1.05f,.35f};
            Conveyor(new Vector3(-1.7f,0,rows[0]),new Vector3(1.85f,0,rows[0]),y,w);Turn(new Vector3(1.85f,0,rows[0]),y,w);
            Conveyor(new Vector3(1.85f,0,rows[0]),new Vector3(1.85f,0,rows[1]),y,w);Turn(new Vector3(1.85f,0,rows[1]),y,w);
            Conveyor(new Vector3(1.85f,0,rows[1]),new Vector3(-1.85f,0,rows[1]),y,w);Turn(new Vector3(-1.85f,0,rows[1]),y,w);
            Conveyor(new Vector3(-1.85f,0,rows[1]),new Vector3(-1.85f,0,rows[2]),y,w);Turn(new Vector3(-1.85f,0,rows[2]),y,w);
            Conveyor(new Vector3(-1.85f,0,rows[2]),new Vector3(1.45f,0,rows[2]),y,w);
            for(int i=0;i<4;i++)Crate(new Vector3(-1.2f+i*.55f,y+.02f,rows[0]),.3f,crates[i%4]);
            for(int i=0;i<3;i++)Crate(new Vector3(1.0f-i*.75f,y+.02f,rows[1]),.3f,crates[(i+2)%4]);
            for(int i=0;i<3;i++)Crate(new Vector3(-1.2f+i*.6f,y+.02f,rows[2]),.3f,crates[(i+1)%4]);
            // Enqueue tower (back left), like the map's blue/coral cabinet.
            Box(new Vector3(-2.12f,1.2f,1.85f),new Vector3(.58f,1.85f,.6f),"Blue");Box(new Vector3(-2.12f,2.16f,1.85f),new Vector3(.66f,.1f,.68f),"Ink");
            Box(new Vector3(-2.12f,.95f,1.43f),new Vector3(.52f,1.35f,.36f),"CrateRed");
            for(int i=0;i<6;i++)Box(new Vector3(-1.85f,.55f+i*.2f,1.43f),new Vector3(.03f,.11f,.3f),"Cream",default,false);
            Box(new Vector3(-2.12f,1.75f,1.535f),new Vector3(.36f,.5f,.03f),"Ink");for(int i=0;i<4;i++)Box(new Vector3(-2.12f,1.92f-i*.11f,1.515f),new Vector3(.25f,.035f,.012f),crates[i],default,false);
            Box(new Vector3(-1.72f,y+.2f,rows[0]),new Vector3(.12f,.5f,.6f),"Ink");
            // Dequeue terminal (front right) with a little monitor.
            Box(new Vector3(2.02f,.55f,.32f),new Vector3(.62f,.6f,.66f),"Cream");Box(new Vector3(2.02f,.87f,.32f),new Vector3(.68f,.06f,.72f),"Blue");
            Box(new Vector3(2.02f,.52f,-.025f),new Vector3(.38f,.26f,.03f),"Ink");Box(new Vector3(1.93f,.56f,-.045f),new Vector3(.1f,.04f,.01f),"CrateYellow",default,false);Box(new Vector3(2.1f,.47f,-.045f),new Vector3(.12f,.04f,.01f),"CrateSky",default,false);
            Beam(new Vector3(2.15f,.9f,.48f),new Vector3(2.15f,1.32f,.6f),.06f,"Slate");Box(new Vector3(2.12f,1.42f,.58f),new Vector3(.5f,.36f,.08f),"Ink",new Vector3(-12,0,0));
            for(int i=0;i<4;i++)Box(new Vector3(2.0f+(i%2)*.1f,1.5f-i*.06f,.53f),new Vector3(.22f,.025f,.01f),crates[i],new Vector3(-12,0,0),false);
            Sign("QUEUE",new Vector3(.15f,1.45f,2.12f),1.6f,.06f);foreach(float x in new[]{-.6f,.9f})Cyl(new Vector3(x,.85f,2.15f),.04f,1.2f,"Slate");
        }

        // 2: a LIFO stack of crates in a frame, a gantry crane pushing the next one on top, a chute popping one out.
        static void StackTower()
        {
            var s=new Vector3(-.15f,0,1.05f);
            Box(s+new Vector3(0,.4f,0),new Vector3(1.3f,.28f,1.3f),"Ink");Box(s+new Vector3(0,.555f,0),new Vector3(1.18f,.04f,1.18f),"Slate");
            Glyph("STACK",s+new Vector3(0,.4f,-.66f),.04f,"VioletGlow");
            foreach(float x in new[]{-.4f,.4f})foreach(float z in new[]{-.4f,.4f})Cyl(s+new Vector3(x,1.42f,z),.045f,1.7f,"Steel");
            for(int i=0;i<4;i++)foreach(float z in new[]{-.4f,.4f})Box(s+new Vector3(0,.95f+i*.4f,z),new Vector3(.84f,.035f,.035f),"Ice",default,false);
            Box(s+new Vector3(0,1.42f,.43f),new Vector3(.8f,1.7f,.025f),"IceFloor",default,false);
            for(int i=0;i<4;i++)Crate(s+new Vector3(0,.575f+i*.4f,0),.38f,crates[i],i%2==0?0:4);
            for(int i=0;i<4;i++)Box(s+new Vector3(-.49f,.77f+i*.4f,-.42f),new Vector3(.07f,.07f,.02f),i==3?"VioletGlow":"Ice",default,false);
            // Gantry crane.
            foreach(float x in new[]{-1.3f,1.0f}){Box(s+new Vector3(x,1.65f,0),new Vector3(.16f,2.75f,.16f),"Orange");Box(s+new Vector3(x,.4f,0),new Vector3(.34f,.24f,.5f),"OrangeDark");}
            Box(s+new Vector3(-.15f,3.05f,0),new Vector3(2.6f,.18f,.22f),"Orange");Box(s+new Vector3(-.15f,3.16f,0),new Vector3(2.5f,.04f,.05f),"Ink",default,false);
            Box(s+new Vector3(0,2.9f,0),new Vector3(.34f,.2f,.34f),"Ink");Cyl(s+new Vector3(0,2.7f,0),.018f,.3f,"Ink");
            Box(s+new Vector3(0,2.53f,0),new Vector3(.3f,.06f,.3f),"Steel");Crate(s+new Vector3(0,2.12f,0),.38f,"CrateRed");
            Arrow(new Vector3(s.x-.42f,2.3f,s.z-.42f),.09f,"VioletGlow");
            Sign("PUSH",new Vector3(-2.05f,1.25f,1.2f),.85f,.045f);Cyl(new Vector3(-2.05f,.65f,1.2f),.035f,.7f,"Slate");
            // Pop chute on the right.
            Beam(s+new Vector3(.45f,1.95f,0),new Vector3(1.95f,.6f,.35f),.34f,"Ice");Beam(s+new Vector3(.45f,2.07f,0),new Vector3(1.95f,.72f,.35f),.06f,"Blue");
            Box(new Vector3(2.0f,.4f,.3f),new Vector3(.66f,.2f,.62f),"Slate");Crate(new Vector3(1.98f,.5f,.25f),.34f,"CrateYellow",-12);
            Sign("POP",new Vector3(2.05f,1.2f,1.25f),.65f,.045f);Cyl(new Vector3(2.05f,.65f,1.25f),.035f,.75f,"Slate");
            Crate(new Vector3(-2.05f,.27f,.35f),.42f,"CrateGreen",8);Crate(new Vector3(-2.05f,.69f,.35f),.34f,"CrateSky",-6);
        }

        // 3: the team board - a big wall board with columns of task cards, a round table of robot pawns, a crate rack.
        static void TeamBoard()
        {
            Box(new Vector3(-.2f,1.38f,1.95f),new Vector3(3.5f,1.75f,.16f),"Slate");Box(new Vector3(-.2f,1.33f,1.865f),new Vector3(3.3f,1.5f,.02f),"Cream");
            foreach(float x in new[]{-1.75f,1.35f})Box(new Vector3(x,.4f,1.95f),new Vector3(.3f,.3f,.5f),"Ink");
            Sign("TEAM",new Vector3(-.2f,2.42f,1.93f),1.05f,.055f);
            string[] heads={"CrateRed","CrateSky","CrateYellow","CrateGreen"};
            for(int col=0;col<4;col++)
            {
                float x=-1.42f+col*.82f;Box(new Vector3(x,1.95f,1.845f),new Vector3(.7f,.14f,.02f),heads[col],default,false);
                if(col<3)Box(new Vector3(x+.41f,1.3f,1.85f),new Vector3(.02f,1.2f,.012f),"Steel",default,false);
                for(int row=0;row<4-col%3;row++)
                {
                    var p=new Vector3(x+(row%2)*.04f-.02f,1.68f-row*.3f,1.84f);Box(p,new Vector3(.56f,.22f,.025f),row==0&&col==3?"MintGlow":"Paper",new Vector3(0,0,(row*5+col*3)%7-3),false);
                    Box(p+new Vector3(-.17f,.04f,-.015f),new Vector3(.12f,.12f,.01f),heads[(row+col)%4],default,false);
                    Box(p+new Vector3(.07f,.04f,-.015f),new Vector3(.24f,.03f,.01f),"Slate",default,false);Box(p+new Vector3(.04f,-.04f,-.015f),new Vector3(.18f,.03f,.01f),"Slate",default,false);
                }
            }
            // Round table with robot pawns and a crate.
            Cyl(new Vector3(-.1f,.36f,.35f),.32f,.18f,"Ink");Cyl(new Vector3(-.1f,.5f,.35f),.13f,.12f,"Slate");
            Cyl(new Vector3(-.1f,.6f,.35f),.92f,.09f,"Cream");Cyl(new Vector3(-.1f,.65f,.35f),.8f,.012f,"Blue");
            for(int i=0;i<5;i++)
            {
                float a=(i*72+18)*Mathf.Deg2Rad;var p=new Vector3(-.1f+Mathf.Sin(a)*.55f,.66f,.35f+Mathf.Cos(a)*.42f);
                Cyl(p+Vector3.up*.11f,.085f,.22f,"White");Ball(p+Vector3.up*.29f,Vector3.one*.17f,"White");Box(p+new Vector3(0,.3f,-.075f),new Vector3(.11f,.05f,.02f),"Ink",default,false);
                Cyl(p+Vector3.up*.03f,.1f,.04f,crates[i%4]);
            }
            Crate(new Vector3(-.1f,.665f,.35f),.24f,"CrateYellow",15);
            // Crate rack (left) and a plant (right).
            foreach(float x in new[]{-2.42f,-1.62f})foreach(float z in new[]{-.15f,.65f})Cyl(new Vector3(x,.9f,z),.035f,1.25f,"Steel");
            foreach(float h in new[]{.45f,1.0f,1.5f})Box(new Vector3(-2.02f,h,.25f),new Vector3(.9f,.05f,.9f),"Slate");
            Crate(new Vector3(-2.2f,.475f,.2f),.4f,"CrateRed");Crate(new Vector3(-1.85f,.475f,.4f),.3f,"CrateSky",10);Crate(new Vector3(-2.0f,1.025f,.25f),.42f,"CrateGreen",-5);
            Plant(new Vector3(2.05f,.27f,.95f));
            Box(new Vector3(1.75f,.5f,.05f),new Vector3(.55f,.45f,.45f),"Blue");Box(new Vector3(1.75f,.86f,.1f),new Vector3(.5f,.3f,.05f),"Ink",new Vector3(-15,0,0));
            for(int i=0;i<3;i++)Box(new Vector3(1.75f,.93f-i*.07f,.07f),new Vector3(.32f-i*.06f,.025f,.01f),crates[i],new Vector3(-15,0,0),false);
        }

        // 4: a binary-tree sorter - a root hub splits crates down two levels of belts into four coloured leaf bins.
        static void TreeSorter()
        {
            const float y=.62f,w=.36f;var root=new Vector3(0,0,1.7f);var kids=new[]{new Vector3(-1.25f,0,.95f),new Vector3(1.25f,0,.95f)};
            float[] leaves={-1.95f,-.65f,.65f,1.95f};
            Hub(root,.5f,.8f);
            for(int k=0;k<2;k++)
            {
                Conveyor(root,kids[k],y,w);Hub(kids[k],.34f,.62f);
                for(int l=0;l<2;l++)
                {
                    var leaf=new Vector3(leaves[k*2+l],0,.0f);Conveyor(kids[k],leaf+new Vector3(0,0,.35f),y-.08f,w*.9f);
                    string m=crates[k*2+l];Box(leaf+new Vector3(0,.42f,0),new Vector3(.62f,.3f,.55f),m);Box(leaf+new Vector3(0,.575f,0),new Vector3(.52f,.02f,.45f),"Ink",default,false);
                    Crate(leaf+new Vector3(-.1f,.45f,-.02f),.26f,m,10);Box(leaf+new Vector3(0,.42f,-.28f),new Vector3(.3f,.12f,.01f),"Paper",default,false);
                }
            }
            Crate(new Vector3(-.62f,y+.02f,1.33f),.24f,"CrateSky",-31);Crate(new Vector3(.62f,y+.02f,1.33f),.24f,"CrateRed",31);
            Crate(new Vector3(-1.62f,y-.06f,.55f),.22f,"CrateRed",-60);Crate(new Vector3(1.6f,y-.06f,.55f),.22f,"CrateGreen",60);
            Box(new Vector3(0,1.55f,1.97f),new Vector3(.08f,1.0f,.08f),"Slate");Sign("TREE",new Vector3(0,2.05f,1.95f),1.0f,.055f);
            // A small tree on the back corner for the legion tree.
            Beam(new Vector3(2.1f,.27f,1.8f),new Vector3(2.05f,1.2f,1.82f),.18f,"WoodEdge");Beam(new Vector3(2.07f,.9f,1.8f),new Vector3(1.8f,1.25f,1.75f),.08f,"WoodEdge");
            for(int i=0;i<6;i++){float a=i*60*Mathf.Deg2Rad;Ball(new Vector3(2.02f+Mathf.Sin(a)*.25f,1.42f+(i%2)*.14f,1.8f+Mathf.Cos(a)*.2f),Vector3.one*.42f,i%2==0?"Leaf":"Green");}
            Ball(new Vector3(2.02f,1.62f,1.8f),Vector3.one*.4f,"Leaf");
        }
        static void Hub(Vector3 p,float r,float h)
        {
            Cyl(p+Vector3.up*(.265f+h*.5f),r,h,"Ink");Cyl(p+Vector3.up*(.265f+h+.03f),r*1.06f,.06f,"Blue");Cyl(p+Vector3.up*(.265f+h*.55f),r*1.02f,.03f,"VioletGlow");
            Ball(p+Vector3.up*(.265f+h+.06f),new Vector3(r*1.3f,r*.7f,r*1.3f),"Ice");
        }

        // 5: a server room - raised-floor seams, a cable-tray road with two cables and data packets queued on it, a back row of
        // racks under a SERVER sign, a monitoring screen (team board), a disk pile (stack), a firewall door (shield), a switch tree.
        static void ServerRoom()
        {
            for(int i=0;i<9;i++)Box(new Vector3(-2.4f+i*.6f,.2665f,0),new Vector3(.014f,.004f,4.4f),"FloorSeam",default,false);
            for(int j=0;j<8;j++)Box(new Vector3(0,.2665f,-2.1f+j*.6f),new Vector3(5.1f,.004f,.014f),"FloorSeam",default,false);
            foreach(float z in new[]{-.2f,.2f})Box(new Vector3(0,.306f,-1.15f+z),new Vector3(5.1f,.008f,.03f),"CableBlue",default,false);
            for(int i=0;i<4;i++)Packet(new Vector3(-1.35f+i*.9f,.3025f,-1.15f),.24f,i%2==0?"Amber":"CableBlue");
            // Racks (back left) under the sign.
            foreach(float x in new[]{-2.05f,-1.4f,-.75f})Rack(new Vector3(x,.265f,1.75f),.6f,1.3f,.62f,(int)(x*10));
            Box(new Vector3(-1.4f,1.82f,1.75f),new Vector3(1.75f,.4f,.06f),"ServerDark");Glyph("SERVER",new Vector3(-1.4f,1.83f,1.715f),.055f,"Amber");
            // Monitoring screen on a console (back right): four columns of cards like the team board.
            Box(new Vector3(1.35f,.45f,1.8f),new Vector3(1.6f,.36f,.5f),"ServerWhite");Box(new Vector3(1.35f,.5f,1.545f),new Vector3(1.4f,.035f,.01f),"ServerGrey",default,false);
            foreach(float x in new[]{.85f,1.85f})Box(new Vector3(x,.85f,1.9f),new Vector3(.07f,.45f,.07f),"ServerGrey");
            Box(new Vector3(1.35f,1.35f,1.9f),new Vector3(1.6f,.92f,.08f),"ServerDark");Box(new Vector3(1.35f,1.35f,1.855f),new Vector3(1.48f,.8f,.01f),"ScreenBlue",default,false);
            for(int col=0;col<4;col++)
            {
                float x=.85f+col*.34f;Box(new Vector3(x,1.66f,1.845f),new Vector3(.28f,.06f,.01f),col%2==0?"Amber":"CableTray",default,false);
                for(int row=0;row<3-col%2;row++)Box(new Vector3(x,1.5f-row*.16f,1.845f),new Vector3(.26f,.11f,.01f),"ServerGrey",default,false);
            }
            // Disk pile (right middle): platters stacked on a spindle, the top one's label amber.
            Cyl(new Vector3(1.95f,.305f,.3f),.42f,.08f,"ServerGrey");
            for(int i=0;i<5;i++)Cyl(new Vector3(1.95f,.38f+i*.09f,.3f),.34f,.07f,i%2==0?"ServerWhite":"DiskSilver");
            Cyl(new Vector3(1.95f,.6f,.3f),.035f,.7f,"ServerDark");Cyl(new Vector3(1.95f,.74f,.3f),.1f,.012f,"Amber");
            // Firewall door (left front): a dark frame round a brick-patterned panel, an amber bar on top.
            var f=new Vector3(-1.95f,.265f,-.25f);
            foreach(float x in new[]{-.5f,.5f})Box(f+new Vector3(x,.52f,0),new Vector3(.1f,1.04f,.16f),"ServerDark");
            Box(f+new Vector3(0,1.07f,0),new Vector3(1.1f,.1f,.16f),"ServerDark");Box(f+new Vector3(0,1.07f,-.085f),new Vector3(.6f,.04f,.01f),"Amber",default,false);
            Box(f+new Vector3(0,.5f,0),new Vector3(.9f,.96f,.06f),"ServerGrey");
            for(int row=0;row<6;row++)
            {
                float y=.1f+row*.16f;Box(f+new Vector3(0,y,-.035f),new Vector3(.9f,.014f,.008f),"ServerDark",default,false);
                for(float x=row%2==0?-.3f:-.15f;x<.45f;x+=.3f)Box(f+new Vector3(x,y+.08f,-.035f),new Vector3(.014f,.16f,.008f),"ServerDark",default,false);
            }
            // Switch tree (middle): one cable from the root switch splits to two, then four, lying low on the floor.
            var root=new Vector3(0,.3f,1.05f);var kids=new[]{new Vector3(-.6f,.3f,.35f),new Vector3(.6f,.3f,.35f)};
            for(int k=0;k<2;k++)
            {
                Beam(root,kids[k],.035f,"CableBlue");
                for(int l=0;l<2;l++){var leaf=new Vector3(kids[k].x+(l==0?-.3f:.3f),.3f,-.35f);Beam(kids[k],leaf,.03f,"CableBlue");Switch(leaf,.24f);}
                Switch(kids[k],.3f);
            }
            Switch(root,.42f);
        }
        // A rack: white body facing the camera (-z), dark grille with thin slats, small status lights top right.
        static void Rack(Vector3 bottom,float w,float h,float d,int seed)
        {
            Box(bottom+Vector3.up*h*.5f,new Vector3(w,h,d),"ServerWhite");Box(bottom+Vector3.up*(h+.015f),new Vector3(w*1.02f,.03f,d*1.02f),"ServerGrey");
            var front=bottom+new Vector3(0,h*.47f,-d*.5f-.008f);Box(front,new Vector3(w*.78f,h*.8f,.02f),"ServerDark",default,false);
            for(float y=-h*.34f;y<h*.3f;y+=.09f)Box(front+new Vector3(0,y,-.012f),new Vector3(w*.66f,.016f,.008f),"ServerGrey",default,false);
            for(int i=0;i<3;i++)Box(front+new Vector3(w*.25f-i*.07f,h*.36f,-.014f),new Vector3(.045f,.03f,.008f),(i+seed)%3==0?"Amber":"CableTray",default,false);
        }
        static void Packet(Vector3 bottom,float s,string label)
        {
            Box(bottom+Vector3.up*s*.4f,new Vector3(s,s*.8f,s),"ServerWhite");Box(bottom+new Vector3(0,s*.45f,-s*.505f),new Vector3(s*.6f,s*.18f,.01f),label,default,false);
        }
        static void Switch(Vector3 at,float w)
        {
            Box(at+Vector3.up*.06f,new Vector3(w,.14f,w*.65f),"ServerWhite");Box(at+new Vector3(-w*.1f,.07f,-w*.33f),new Vector3(w*.6f,.03f,.01f),"ServerDark",default,false);
            Box(at+new Vector3(w*.35f,.07f,-w*.33f),new Vector3(.035f,.03f,.01f),"Amber",default,false);
        }
    }
}
