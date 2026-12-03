using UnityEngine;

namespace CodingGame.Defense
{
    [CreateAssetMenu(menuName = "CodingGame/Defense/Enemy")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        public string displayName;
        [TextArea] public string description;
        public EnemySpec stats = new EnemySpec();
        public DefenseActorView prefab;
        [Tooltip("군단 트리: 대장 아래 마디의 모델(비우면 prefab)")] public DefenseActorView nodePrefab;
        public Texture icon;
        // The look this enemy has as a wave's boss (2026-12-03: the teammate's HeavyArmorBoss, Boss.prefab); empty: its own prefab
        // and icon. Gameplay (stats, aura, entrance, boss bar) does not change with it.
        [Tooltip("보스로 나올 때의 모델(비우면 prefab)")] public DefenseActorView bossPrefab;
        [Tooltip("보스로 나올 때의 그림(다음 웨이브 카드·보스 바, 비우면 icon)")] public Texture bossIcon;
        public DefenseActorView ViewFor(bool boss) => boss && bossPrefab ? bossPrefab : prefab;
        public Texture IconFor(bool boss) => boss && bossPrefab && bossIcon ? bossIcon : icon;
    }
}
