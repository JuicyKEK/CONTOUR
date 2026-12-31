using Game.Scripts.PlayerHands.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.PlayerHands.Runtime.Core
{
    /// <summary>
    /// Одна рука скелета игрока (кости Player*.R или .L): ставит плечо, локоть, кисть и пальцы. Скелет при создании
    /// обязан стоять в позе привязки: руки в стороны, ладони вниз. Как повёрнуты оси самих костей - неважно.
    /// </summary>
    public sealed class PlayerArm
    {
        // Углы трёх суставов пальца, сжатого в кулак.
        private const float Knuckle1 = 60f;
        private const float Knuckle2 = 82f;
        private const float Knuckle3 = 60f;
        // Большой палец сгибается меньше остальных.
        private const float ThumbShare = 0.55f;
        // Какую долю поворота кисти вокруг предплечья берёт на себя предплечье.
        private const float ForearmTwistShare = 0.55f;
        // Дотянувшись, рука остаётся чуть согнутой.
        private const float Slack = 1.03f;
        // Срез модели у плеча уходит вниз из кадра, когда плечо вытянуто: на столько метров за каждую лишнюю длину.
        private const float ShoulderDrop = 0.11f;
        private const float MaxShoulderDrop = 0.4f;

        private static readonly string[] s_FingerNames = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        private readonly struct Joint
        {
            public readonly Transform Bone;
            public readonly Quaternion Rest;
            public readonly Vector3 CurlAxis;
            public readonly Vector3 InAxis;
            public readonly Vector3 SpreadAxis;
            public readonly Vector3 DownAxis;

            public Joint(Transform bone, Vector3 curlAxis, Vector3 inAxis, Vector3 spreadAxis, Vector3 downAxis)
            {
                Bone = bone;
                Rest = bone.localRotation;
                Quaternion toBone = Quaternion.Inverse(bone.rotation);
                CurlAxis = toBone * curlAxis;
                InAxis = toBone * inAxis;
                SpreadAxis = toBone * spreadAxis;
                DownAxis = toBone * downAxis;
            }
        }

        private readonly Transform m_Upper;
        private readonly Transform m_Fore;
        private readonly Transform m_Hand;
        private readonly Quaternion m_UpperOffset;
        private readonly Quaternion m_ForeOffset;
        private readonly Quaternion m_HandOffset;
        private readonly Quaternion m_HandInFore;
        private readonly Vector3 m_UpperAxis;
        private readonly Vector3 m_UpperScale;
        private readonly float m_UpperLength;
        private readonly float m_ForeLength;
        private readonly Joint[] m_Fingers = new Joint[15];

        public PlayerArm(Transform root, HandSide side)
        {
            string suffix = side == HandSide.Right ? ".R" : ".L";
            // К большому пальцу: у правой руки ладонью вниз - влево.
            ThumbSign = side == HandSide.Right ? -1f : 1f;
            m_Upper = FindBone(root, "PlayerUpperArm" + suffix);
            m_Fore = FindBone(root, "PlayerForeArm" + suffix);
            m_Hand = FindBone(root, "PlayerHand" + suffix);
            var middle = FindBone(root, "PlayerMiddle1" + suffix);
            var thumb = FindBone(root, "PlayerThumb1" + suffix);
            var pinky = FindBone(root, "PlayerPinky1" + suffix);

            if (m_Upper == null || m_Fore == null || m_Hand == null || middle == null || thumb == null || pinky == null)
            {
                return;
            }

            m_UpperLength = Vector3.Distance(m_Upper.position, m_Fore.position);
            m_ForeLength = Vector3.Distance(m_Fore.position, m_Hand.position);

            Vector3 along = (middle.position - m_Upper.position).normalized;
            Vector3 toThumb = Vector3.ProjectOnPlane(thumb.position - pinky.position, along).normalized;
            Vector3 back = side == HandSide.Right ? Vector3.Cross(toThumb, along) : Vector3.Cross(along, toThumb);
            // Рука в сторону, ладонь вниз: локоть смотрит назад, большой палец - вперёд.
            Quaternion armRest = Quaternion.LookRotation(along, -toThumb);
            Quaternion handRest = Quaternion.LookRotation(along, back);
            m_UpperOffset = Quaternion.Inverse(armRest) * m_Upper.rotation;
            m_ForeOffset = Quaternion.Inverse(armRest) * m_Fore.rotation;
            m_HandOffset = Quaternion.Inverse(handRest) * m_Hand.rotation;
            m_HandInFore = Quaternion.Inverse(armRest) * handRest;
            m_UpperScale = m_Upper.localScale;
            m_UpperAxis = Quaternion.Inverse(m_Upper.rotation) * along;
            m_UpperAxis = new Vector3(Mathf.Abs(m_UpperAxis.x), Mathf.Abs(m_UpperAxis.y), Mathf.Abs(m_UpperAxis.z));

            for (int finger = 0; finger < s_FingerNames.Length; finger++)
            {
                for (int joint = 0; joint < 3; joint++)
                {
                    var bone = FindBone(root, "Player" + s_FingerNames[finger] + (joint + 1) + suffix);

                    if (bone == null)
                    {
                        return;
                    }

                    // Большой палец сгибается поперёк ладони, остальные - к ладони.
                    Vector3 down = Vector3.Cross(along, -back);
                    Vector3 spread = Vector3.Cross(along, toThumb);
                    m_Fingers[finger * 3 + joint] = new Joint(bone, finger == 0 ? -spread : down, Vector3.Cross(toThumb, -back), spread, down);
                }
            }

            // Плечо вытягивается вдоль себя, предплечье и кисть за ним растягиваться не должны.
            m_Fore.SetParent(root, true);
            IsReady = true;
        }

        /// <summary>Все кости на месте.</summary>
        public bool IsReady { get; }

        public float ThumbSign { get; }

        /// <summary>
        /// Не дальше скольких метров от плеча запястью стоять, чтобы плечо не вытягивалось.
        /// </summary>
        public float Reach => (m_UpperLength + m_ForeLength) / Slack;

        /// <summary>
        /// Поставить руку: shoulder и wrist - в мире, hand - поворот кисти (z - пальцы, y - тыльная сторона), pole - куда
        /// торчит локоть, down - вниз из кадра. До предмета дальше, чем достаёт рука, - вытягивается плечо: его почти не видно, а кисть и
        /// предплечье остаются настоящего размера.
        /// </summary>
        public void Solve(Vector3 shoulder, Vector3 wrist, Quaternion hand, Vector3 pole, Vector3 down)
        {
            float upper = Mathf.Max(m_UpperLength, Vector3.Distance(shoulder, wrist) * Slack - m_ForeLength);
            shoulder += down * Mathf.Min(MaxShoulderDrop, (upper / m_UpperLength - 1f) * ShoulderDrop);
            upper = Mathf.Max(m_UpperLength, Vector3.Distance(shoulder, wrist) * Slack - m_ForeLength);
            Vector3 elbow = TwoBoneSolver.SolveElbow(shoulder, wrist, pole, upper, m_ForeLength, out var bend);
            Quaternion fore = Quaternion.LookRotation(wrist - elbow, bend);
            float twist = GetTwist(Quaternion.Inverse(fore * m_HandInFore) * hand);

            m_Upper.localScale = Vector3.Scale(m_UpperScale, Vector3.one + m_UpperAxis * (upper / m_UpperLength - 1f));
            m_Upper.SetPositionAndRotation(shoulder, Quaternion.LookRotation(elbow - shoulder, bend) * m_UpperOffset);
            m_Fore.SetPositionAndRotation(elbow, fore * Quaternion.AngleAxis(twist * ForearmTwistShare, Vector3.forward) * m_ForeOffset);
            m_Hand.SetPositionAndRotation(wrist, hand * m_HandOffset);
        }

        public void SetFingers(in HandShape shape)
        {
            SetFinger(1, shape.Index, shape.Spread);
            SetFinger(2, shape.Middle, 0f);
            SetFinger(3, shape.Ring, -shape.Spread);
            SetFinger(4, shape.Pinky, -2f * shape.Spread);

            float curl = shape.Thumb * ThumbShare;
            ref readonly var root = ref m_Fingers[0];
            root.Bone.localRotation = root.Rest * Quaternion.AngleAxis(shape.ThumbDown, root.DownAxis) * Quaternion.AngleAxis(shape.ThumbIn, root.InAxis) * Quaternion.AngleAxis(curl * Knuckle1, root.CurlAxis);
            SetJoint(m_Fingers[1], curl * Knuckle2);
            SetJoint(m_Fingers[2], curl * Knuckle3);
        }

        private void SetFinger(int finger, float curl, float spread)
        {
            ref readonly var root = ref m_Fingers[finger * 3];
            root.Bone.localRotation = root.Rest * Quaternion.AngleAxis(spread, root.SpreadAxis) * Quaternion.AngleAxis(curl * Knuckle1, root.CurlAxis);
            SetJoint(m_Fingers[finger * 3 + 1], curl * Knuckle2);
            SetJoint(m_Fingers[finger * 3 + 2], curl * Knuckle3);
        }

        private static void SetJoint(in Joint joint, float angle)
        {
            joint.Bone.localRotation = joint.Rest * Quaternion.AngleAxis(angle, joint.CurlAxis);
        }

        /// <summary>
        /// Сколько в повороте поворота вокруг z, градусы -180..180.
        /// </summary>
        private static float GetTwist(Quaternion rotation)
        {
            return Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(rotation.z, rotation.w) * Mathf.Rad2Deg);
        }

        private static Transform FindBone(Transform root, string boneName)
        {
            foreach (var bone in root.GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == boneName)
                {
                    return bone;
                }
            }

            return null;
        }
    }
}