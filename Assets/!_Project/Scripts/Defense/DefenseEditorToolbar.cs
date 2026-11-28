using UnityEngine;
using UnityEngine.UI;
namespace CodingGame.Defense {
 // The code editor's top-right buttons (닫기, 비우기, the hint, the block guide's i), right to left at the places the prefab
 // gives them; a hidden one's slot closes up, so the ones to its left move right by the distance to the next slot.
 public sealed class DefenseEditorToolbar:MonoBehaviour {
  [SerializeField] Button[] rightToLeft=System.Array.Empty<Button>();
  Vector2[] rest;
  int visible=-1;
  void Awake(){rest=new Vector2[rightToLeft.Length];for(int i=0;i<rightToLeft.Length;i++)if(rightToLeft[i])rest[i]=((RectTransform)rightToLeft[i].transform).anchoredPosition;}
  void OnEnable(){visible=-1;}
  void LateUpdate(){int mask=0;for(int i=0;i<rightToLeft.Length;i++)if(rightToLeft[i]&&rightToLeft[i].gameObject.activeSelf)mask|=1<<i;if(mask!=visible){Reflow();visible=mask;}}
  void Reflow(){
   if(rest==null)return;
   var shift=Vector2.zero;
   for(int i=0;i<rightToLeft.Length;i++){
    var button=rightToLeft[i];if(!button)continue;
    if(!button.gameObject.activeSelf){if(i+1<rest.Length)shift+=rest[i]-rest[i+1];continue;}
    ((RectTransform)button.transform).anchoredPosition=rest[i]+shift;
   }
  }
 }
}
