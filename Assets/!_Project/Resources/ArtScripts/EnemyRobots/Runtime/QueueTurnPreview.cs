using System.Collections.Generic;
using UnityEngine;

namespace CodingGame.Art.EnemyRobots
{
    [ExecuteAlways,DisallowMultipleComponent]
    public sealed class QueueTurnPreview : MonoBehaviour
    {
        [HideInInspector] public QueueTrainPathFollower follower;
        [HideInInspector] public AnimationClip moveClip;
        [HideInInspector] public Camera testCamera,comparisonCamera;
        [HideInInspector] public LineRenderer routeLine;
        [InspectorName("테스트 재생")] public bool running;
        [InspectorName("이동 속도"),Range(.1f,3)] public float speed=1.3f;
        [InspectorName("이동 거리"),Min(0)] public float distance=3;
        [InspectorName("코너 반경"),Range(3.5f,4.5f)] public float cornerRadius=3.5f;
        [HideInInspector] public Vector2 routeSize=new Vector2(12,10);
        [SerializeField,HideInInspector] bool testView;
        bool dirty=true;
        double previousTick;
        float sampledDistance=float.NaN;
        void OnEnable()
        {
            dirty=true;
            if(testCamera&&testCamera.gameObject.scene==gameObject.scene)testCamera.enabled=testView;
            if(comparisonCamera&&comparisonCamera.gameObject.scene==gameObject.scene)comparisonCamera.enabled=!testView;
#if UNITY_EDITOR
            previousTick=UnityEditor.EditorApplication.timeSinceStartup;
            UnityEditor.EditorApplication.update+=EditorTick;
#endif
        }
        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update-=EditorTick;
#endif
            if(testCamera&&testCamera.enabled){testCamera.enabled=false;if(comparisonCamera&&comparisonCamera.gameObject.scene==gameObject.scene)comparisonCamera.enabled=true;}
        }
        void OnValidate(){dirty=true;}
        void LateUpdate(){if(Application.isPlaying){if(running)distance+=Time.deltaTime*speed;Evaluate();}}
#if UNITY_EDITOR
        void EditorTick()
        {
            if(!this||!isActiveAndEnabled||Application.isPlaying||UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode||UnityEditor.EditorApplication.isCompiling||!gameObject.scene.isLoaded||UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene))return;
            double now=UnityEditor.EditorApplication.timeSinceStartup;double elapsed=now-previousTick;if(elapsed<1.0/30)return;previousTick=now;
            if(running)distance+=(float)System.Math.Min(elapsed,.1)*speed;
            if(transform.hasChanged){dirty=true;transform.hasChanged=false;}
            if(!dirty&&!running&&Mathf.Approximately(sampledDistance,distance))return;
            Evaluate();UnityEditor.EditorApplication.QueuePlayerLoopUpdate();UnityEditor.SceneView.RepaintAll();
        }
#endif
        public static Vector3[] RoundedRoute(float width,float depth,float radius)
        {
            float halfX=width*.5f,halfZ=depth*.5f,r=Mathf.Clamp(radius,.1f,Mathf.Min(halfX,halfZ));var result=new List<Vector3>();
            for(int corner=0;corner<4;corner++)
            {
                float cx=(corner==0||corner==3?1:-1)*(halfX-r),cz=(corner<2?1:-1)*(halfZ-r);
                for(int step=0;step<=20;step++){float a=(corner*90+step*4.5f)*Mathf.Deg2Rad;result.Add(new Vector3(cx+Mathf.Cos(a)*r,0,cz+Mathf.Sin(a)*r));}
            }
            return result.ToArray();
        }
        public void RebuildPath()
        {
            if(!follower)return;var local=RoundedRoute(routeSize.x,routeSize.y,cornerRadius);var world=new Vector3[local.Length];
            for(int i=0;i<local.Length;i++)world[i]=transform.TransformPoint(local[i]);follower.SetPath(world,true);
            if(routeLine){routeLine.useWorldSpace=false;routeLine.loop=true;routeLine.positionCount=local.Length;for(int i=0;i<local.Length;i++)routeLine.SetPosition(i,local[i]+Vector3.up*.025f);}
            dirty=false;
        }
        public void Evaluate()
        {
            if(!follower)return;if(transform.hasChanged){dirty=true;transform.hasChanged=false;}if(dirty||follower.Length<=0)RebuildPath();
            if(moveClip)moveClip.SampleAnimation(follower.gameObject,Mathf.Repeat(distance/(4*Mathf.PI*.16f),1)*moveClip.length);
            follower.ApplyDistance(distance);sampledDistance=distance;
        }
        public void ShowTestView(bool show)
        {
            testView=show;if(testCamera)testCamera.enabled=show;if(comparisonCamera&&comparisonCamera.gameObject.scene==gameObject.scene)comparisonCamera.enabled=!show;
            if(show){running=true;Evaluate();}
        }
        public void Restart(){distance=0;Evaluate();}
        [ContextMenu("회전 테스트 보기")] void ViewTest(){ShowTestView(true);}
        [ContextMenu("비교 화면으로 복귀")] void ViewComparison(){ShowTestView(false);}
    }
}
