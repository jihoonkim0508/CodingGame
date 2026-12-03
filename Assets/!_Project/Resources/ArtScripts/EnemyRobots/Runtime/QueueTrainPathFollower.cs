using System;
using System.Collections.Generic;
using UnityEngine;

namespace CodingGame.Art.EnemyRobots
{
    // Call ApplyDistance after the Animator has evaluated. No route is driven automatically.
    [DisallowMultipleComponent]
    public sealed class QueueTrainPathFollower : MonoBehaviour
    {
        public Transform[] modules;
        [Min(.1f)] public float spacing=1.10f;
        [Min(.05f)] public float wheelBase=.63f;
        public float frontHitchOffset=.52f;
        Vector3[] points;
        float[] cumulative;
        bool closed;
        public float Length { get; private set; }

        public void SetPath(IReadOnlyList<Vector3> worldPoints,bool loop)
        {
            if(worldPoints==null)throw new ArgumentNullException(nameof(worldPoints));
            var clean=new List<Vector3>();
            foreach(var p in worldPoints)
            {
                if(float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsNaN(p.z)||float.IsInfinity(p.x)||float.IsInfinity(p.y)||float.IsInfinity(p.z))throw new ArgumentException("Path points must be finite.");
                if(clean.Count==0||Vector3.Distance(clean[clean.Count-1],p)>.0001f)clean.Add(p);
            }
            if(loop&&clean.Count>1&&Vector3.Distance(clean[0],clean[clean.Count-1])<.0001f)clean.RemoveAt(clean.Count-1);
            if(clean.Count<2)throw new ArgumentException("A path needs at least two distinct points.");
            points=clean.ToArray();closed=loop;int segments=loop?points.Length:points.Length-1;cumulative=new float[segments+1];
            for(int i=0;i<segments;i++)cumulative[i+1]=cumulative[i]+Vector3.Distance(points[i],points[(i+1)%points.Length]);
            Length=cumulative[segments];
        }

        public Vector3 Sample(float distance)
        {
            if(points==null||Length<=0)throw new InvalidOperationException("SetPath must be called before sampling.");
            if(closed)distance=Mathf.Repeat(distance,Length);
            else if(distance<0)return points[0]+(points[1]-points[0]).normalized*distance;
            else if(distance>Length)return points[points.Length-1]+(points[points.Length-1]-points[points.Length-2]).normalized*(distance-Length);
            int index=Array.BinarySearch(cumulative,distance);if(index<0)index=~index-1;index=Mathf.Clamp(index,0,cumulative.Length-2);
            return Vector3.LerpUnclamped(points[index],points[(index+1)%points.Length],(distance-cumulative[index])/(cumulative[index+1]-cumulative[index]));
        }

        public void ApplyDistance(float headDistance)
        {
            if(points==null||modules==null)return;
            for(int i=0;i<modules.Length;i++)
            {
                var module=modules[i];if(!module)continue;float d=headDistance-i*spacing;
                var heading=Sample(d+wheelBase*.5f)-Sample(d-wheelBase*.5f);
                module.SetPositionAndRotation(Sample(d),heading.sqrMagnitude>.000001f?Quaternion.LookRotation(heading,Vector3.up):module.rotation);
            }
            for(int i=0;i<modules.Length-1;i++)
            {
                if(!modules[i]||!modules[i+1])continue;
                var hitch=modules[i].Find("Suspension/RearHitch");var nextBody=modules[i+1].Find("Suspension");if(!hitch||!nextBody)continue;
                var target=nextBody.TransformPoint(new Vector3(0,.245f,frontHitchOffset));var away=hitch.position-target;
                if(away.sqrMagnitude<.000001f)continue;
                hitch.rotation=Quaternion.LookRotation(away,Vector3.up);
                var scale=hitch.localScale;scale.z=Mathf.Clamp((away.magnitude+.09f)/.21f,.55f,1.6f);hitch.localScale=scale;
            }
        }
    }
}
