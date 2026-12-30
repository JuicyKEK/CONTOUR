using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>
    /// Руки ChainedSuit по линии тугой цепи: пока он скован и растянут (обе руки на цепях или на коленях), плечо каждой руки на цепи
    /// поворачивается так, чтобы предплечье (ForeArm -> Hand) смотрело на выход цепи лебёдки, но не больше Arm Aim Max Degrees.
    /// Вес нарастает и спадает за Arm Aim Seconds. Применяется после анимации (LateUpdate), до цепей лебёдок (они рисуются позже).
    /// </summary>
    public sealed class ChainedSuitArmAim
    {
        private readonly ChainedSuitSettingsSO m_Settings;
        private readonly ChainedSuitBonds m_Bonds;
        private readonly Arm[] m_Arms = new Arm[2];
        private float m_Weight;

        public ChainedSuitArmAim(ChainedSuitSettingsSO settings, ChainedSuitBonds bonds, Transform root)
        {
            m_Settings = settings;
            m_Bonds = bonds;
            m_Arms[0] = new Arm(ChainedSuitSlot.LeftHand, root, settings, settings.LeftSuffix);
            m_Arms[1] = new Arm(ChainedSuitSlot.RightHand, root, settings, settings.RightSuffix);
        }

        /// <summary>На сколько градусов в последний раз довернули предплечье (левое, правое) - для отладки и проверки.</summary>
        public Vector2 LastDegrees { get; private set; }

        /// <summary>Угол между предплечьем и линией цепи до поправки (левое, правое).</summary>
        public Vector2 LastMismatch { get; private set; }

        public void Apply(float deltaTime)
        {
            bool isStretched = m_Bonds.IsBound || m_Bonds.IsKneeling;
            float step = deltaTime / Mathf.Max(0.01f, m_Settings.ArmAimSeconds);
            m_Weight = Mathf.MoveTowards(m_Weight, isStretched ? m_Settings.ArmAimWeight : 0f, step);

            if (m_Weight <= 0f)
            {
                LastDegrees = Vector2.zero;
                return;
            }

            var degrees = Vector2.zero;
            var mismatch = Vector2.zero;

            for (int i = 0; i < m_Arms.Length; i++)
            {
                var arm = m_Arms[i];

                if (!arm.IsValid || !m_Bonds.TryGetAnchor(arm.Slot, out var anchor))
                {
                    continue;
                }

                var current = arm.Hand.position - arm.ForeArm.position;
                var wanted = anchor - arm.ForeArm.position;

                if (current.sqrMagnitude < 1e-6f || wanted.sqrMagnitude < 1e-6f)
                {
                    continue;
                }

                var full = Quaternion.FromToRotation(current, wanted);
                var limited = Quaternion.RotateTowards(Quaternion.identity, full, m_Settings.ArmAimMaxDegrees);
                var turn = Quaternion.Slerp(Quaternion.identity, limited, m_Weight);
                arm.UpperArm.rotation = turn * arm.UpperArm.rotation;
                mismatch[i] = Vector3.Angle(current, wanted);
                degrees[i] = Quaternion.Angle(Quaternion.identity, turn);
            }

            LastDegrees = degrees;
            LastMismatch = mismatch;
        }

        private readonly struct Arm
        {
            public readonly ChainedSuitSlot Slot;
            public readonly Transform UpperArm;
            public readonly Transform ForeArm;
            public readonly Transform Hand;

            public Arm(ChainedSuitSlot slot, Transform root, ChainedSuitSettingsSO settings, string suffix)
            {
                Slot = slot;
                UpperArm = Find(root, settings.UpperArmName + suffix);
                ForeArm = Find(root, settings.ForeArmName + suffix);
                Hand = Find(root, settings.HandName + suffix);
            }

            public bool IsValid => UpperArm != null && ForeArm != null && Hand != null;

            private static Transform Find(Transform root, string name)
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == name)
                    {
                        return t;
                    }
                }

                return null;
            }
        }
    }
}
