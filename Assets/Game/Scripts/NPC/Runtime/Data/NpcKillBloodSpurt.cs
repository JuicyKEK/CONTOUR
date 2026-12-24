using System;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>Чья кость у раны (или чей меш в списке кусков): манекен игрока в анимации убийства или сам монстр.</summary>
    public enum NpcKillBloodBoneOwner
    {
        [InspectorName("Манекен игрока")]
        PlayerDummy = 0,

        [InspectorName("Монстр")]
        Monster = 1,
    }

    /// <summary>Какая рана: культя бьёт струёй и толчками сердца; оторванный кусок - коротко плеснёт, потом нить и капли вниз.</summary>
    public enum NpcKillBloodWoundKind
    {
        [InspectorName("Культя")]
        Stump = 0,

        [InspectorName("Оторванный кусок")]
        Piece = 1,
    }

    /// <summary>
    /// Кровь из одной раны в анимации убийства. Культя: с From Seconds короткая сильная струя веером, потом несколько слабеющих
    /// толчков в такт сердцу, потом капли до To Seconds. Кусок: короткий всплеск, потом нить и капли прямо вниз.
    /// Как выглядит кровь (цвет, толщина, сила, толчки) - у вида крови на модели (SellerKillBloodView, Look).
    /// Кость, направление и секунды даёт аниматор.
    /// </summary>
    [Serializable]
    public struct NpcKillBloodSpurt
    {
        [Tooltip("Для себя: что это за рана (например «правая культя», «правый кусок», «левая культя у плеча»).")]
        public string Name;

        [Tooltip("Культя (струя и толчки сердца) или оторванный кусок (короткий всплеск, потом нить и капли вниз).")]
        public NpcKillBloodWoundKind Kind;

        [Tooltip("Чья кость: манекен игрока (руки игрока) или монстр.")]
        public NpcKillBloodBoneOwner Owner;

        [Tooltip("Имя кости раны - как в скелете FBX (например 'LowerArm.R'). Кровь идёт из точки кости, если не задан сдвиг.")]
        public string Bone;

        [Tooltip("Сдвиг раны от точки кости, в осях и единицах кости, как в FBX (м при масштабе модели 1; в игре растёт с масштабом модели).")]
        public Vector3 Offset;

        [Tooltip("Куда бьёт кровь, в осях кости (длина не важна). Ноль - по оси Y кости. У куска нить и капли всё равно идут вниз.")]
        public Vector3 Direction;

        [Tooltip("С какой секунды анимации убийства (момент отрыва): с неё струя (у куска - всплеск).")]
        [Min(0f)] public float FromSeconds;

        [Tooltip("До какой секунды анимации убийства идут капли. Что уже летит - долетает.")]
        [Min(0f)] public float ToSeconds;

        [Tooltip("Сила раны: 1 - полная; меньше - слабее. 0 - как 1.")]
        [Min(0f)] public float Strength;

        public bool IsSet => !string.IsNullOrEmpty(Bone) && ToSeconds > FromSeconds;
        public float Power => Strength > 0f ? Strength : 1f;
        public Vector3 LocalDirection => Direction.sqrMagnitude > 1e-8f ? Direction.normalized : Vector3.up;
    }

    /// <summary>
    /// Когда виден меш в анимации убийства (целая рука, рука в момент разрыва, культя, кусок). Пока идёт эта анимация, меш виден
    /// только с From до To (окон у меша может быть несколько); To не больше From - меш скрыт всё это убийство.
    /// Вне убийства меш такой, как на префабе (новые меши манекена там выключены); убийство прервали или монстр пропал -
    /// всем мешам списка возвращается, как было до него. Кусок монстра, у которого ни в одной анимации нет окна с 0,
    /// скрыт с начала игры (в FBX монстра виден всё).
    /// </summary>
    [Serializable]
    public struct NpcKillMeshWindow
    {
        [Tooltip("Чей меш: манекен игрока или монстр.")]
        public NpcKillBloodBoneOwner Owner;

        [Tooltip("Имя объекта меша - как в FBX (например 'Arms', 'Arms_TornR_Split', 'Arms_TornR', 'Arms_TornR_Part').")]
        public string Mesh;

        [Tooltip("С какой секунды анимации убийства меш виден. 0 - с начала.")]
        [Min(0f)] public float FromSeconds;

        [Tooltip("До какой секунды меш виден. 999 - до конца анимации (и после неё, пока игра не загрузится). Не больше From (например 0 и 0) - скрыт всё это убийство.")]
        [Min(0f)] public float ToSeconds;

        public bool IsSet => !string.IsNullOrEmpty(Mesh);
        public bool ShownAt(float seconds) => seconds >= FromSeconds && seconds < ToSeconds;
    }

    /// <summary>Кровь и куски в одной анимации убийства (Clip - та же, что в Kill Clips профиля).</summary>
    [Serializable]
    public struct NpcKillBlood
    {
        [Tooltip("Анимация убийства - та же, что в списке Kill Clips профиля.")]
        [NpcClipPreview] public AnimationClip Clip;

        [Tooltip("Раны: культя и оторванный кусок, обе руки - вид раны, кость, направление в её осях, с какой и до какой секунды.")]
        public NpcKillBloodSpurt[] Wounds;

        [Tooltip("Какой меш когда виден: целая рука до отрыва, рука в момент разрыва, потом культя и кусок - имя меша, с какой и до какой секунды.")]
        public NpcKillMeshWindow[] Meshes;
    }
}
