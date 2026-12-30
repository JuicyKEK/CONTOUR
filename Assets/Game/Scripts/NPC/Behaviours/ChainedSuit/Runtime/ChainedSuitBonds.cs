using Game.Scripts.Lab.Runtime.Data;
using Game.Scripts.Lab.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>Оковы ChainedSuit: левая рука, правая рука, шея.</summary>
    public enum ChainedSuitSlot
    {
        LeftHand = 0,
        RightHand = 1,
        Neck = 2
    }

    /// <summary>
    /// Какие оковы ChainedSuit держат лебёдки (IWinchHold) и что из этого следует:
    ///  - одна рука - на привязи: корень не отходит по полу от выхода цепи дальше, чем пускает цепь лебёдки (её длина - Leash
    ///    Length из настроек лебёдки - за вычетом высоты выхода над запястьем);
    ///  - обе руки - скован (мечется на месте); рука, пойманная раньше, вырывается первой (OldestHand);
    ///  - шея - на коленях навсегда (IsForever). После загрузки с флагом «скован» - тоже навсегда, лебёдки цепляются сами.
    /// Шею можно взять только при двух скованных руках. Лебёдка «любой руки» берёт руку со своей стороны от точки удержания (Hold
    /// Point смотрит, куда он будет смотреть там: лебёдка справа от неё - правую руку), без точки - ближнюю.
    /// </summary>
    public sealed class ChainedSuitBonds
    {
        private readonly Bond[] m_Bonds = new Bond[3];
        private readonly Transform[] m_Points = new Transform[3];
        private readonly Transform m_Self;
        private readonly Transform m_HoldPoint;
        private int m_Serial;

        public ChainedSuitBonds(Transform self, Transform leftPoint, Transform rightPoint, Transform neckPoint, Transform holdPoint = null)
        {
            m_Self = self;
            m_HoldPoint = holdPoint;
            m_Points[(int)ChainedSuitSlot.LeftHand] = leftPoint;
            m_Points[(int)ChainedSuitSlot.RightHand] = rightPoint;
            m_Points[(int)ChainedSuitSlot.Neck] = neckPoint;
        }

        /// <summary>На коленях навсегда: шея взята или загрузка с флагом «скован».</summary>
        public bool IsForever { get; private set; }

        public int HandCount => (IsHeld(ChainedSuitSlot.LeftHand) ? 1 : 0) + (IsHeld(ChainedSuitSlot.RightHand) ? 1 : 0);
        public bool IsKneeling => IsForever || IsHeld(ChainedSuitSlot.Neck);
        public bool IsBound => HandCount == 2 && !IsKneeling;
        public bool IsLeashed => HandCount == 1 && !IsKneeling;
        public bool IsFree => HandCount == 0 && !IsKneeling;

        public bool IsHeld(ChainedSuitSlot slot) => m_Bonds[(int)slot].IsHeld;

        /// <summary>Точка на теле (запястье, загривок). Нет такой в модели - корень.</summary>
        public Transform Point(ChainedSuitSlot slot) => m_Points[(int)slot] != null ? m_Points[(int)slot] : m_Self;

        /// <summary>Что возьмёт зажим, летящий с from: шея - только при двух руках; любая рука - со стороны лебёдки (или ближняя).</summary>
        public bool TryResolve(WinchCatch what, Vector3 from, out ChainedSuitSlot slot)
        {
            slot = ChainedSuitSlot.LeftHand;

            if (IsKneeling)
            {
                return false;
            }

            switch (what)
            {
                case WinchCatch.Neck:
                    slot = ChainedSuitSlot.Neck;
                    return HandCount == 2;

                case WinchCatch.LeftHand:
                    slot = ChainedSuitSlot.LeftHand;
                    return !IsHeld(slot);

                case WinchCatch.RightHand:
                    slot = ChainedSuitSlot.RightHand;
                    return !IsHeld(slot);

                default:
                    return TryHand(from, s => !IsHeld(s), out slot);
            }
        }

        /// <summary>Навсегда скованный (загрузка): какую оковы ещё не держит ни одна цепь и возьмёт эта лебёдка.</summary>
        public bool TryResolveRestore(WinchCatch what, Vector3 from, out ChainedSuitSlot slot)
        {
            slot = ChainedSuitSlot.Neck;

            if (!IsForever)
            {
                return false;
            }

            switch (what)
            {
                case WinchCatch.Neck:
                    return m_Bonds[(int)slot].Hold == null;

                case WinchCatch.LeftHand:
                    slot = ChainedSuitSlot.LeftHand;
                    return m_Bonds[(int)slot].Hold == null;

                case WinchCatch.RightHand:
                    slot = ChainedSuitSlot.RightHand;
                    return m_Bonds[(int)slot].Hold == null;

                default:
                    return TryHand(from, s => m_Bonds[(int)s].Hold == null, out slot);
            }
        }

        /// <summary>Зажим взял оковы: привязь - от выхода цепи на длину цепи лебёдки (не ближе, чем он стоял в миг захвата).</summary>
        public void Bind(ChainedSuitSlot slot, IWinchHold hold)
        {
            var flat = m_Self.position - hold.Anchor;
            flat.y = 0f;
            m_Bonds[(int)slot] = new Bond { IsHeld = true, Hold = hold, Radius = flat.magnitude, Order = ++m_Serial };

            if (slot == ChainedSuitSlot.Neck)
            {
                IsForever = true;
            }
        }

        /// <summary>После загрузки: на коленях навсегда, все оковы держатся (цепи лебёдки прицепят сами - Attach).</summary>
        public void MarkForever()
        {
            IsForever = true;

            for (int i = 0; i < m_Bonds.Length; i++)
            {
                m_Bonds[i].IsHeld = true;
                m_Bonds[i].Order = ++m_Serial;
            }
        }

        /// <summary>Навсегда скованный: цепь лебёдки прицеплена к оковам (без привязи и сигналов).</summary>
        public void Attach(ChainedSuitSlot slot, IWinchHold hold)
        {
            m_Bonds[(int)slot].IsHeld = true;
            m_Bonds[(int)slot].Hold = hold;
        }

        /// <summary>Рука, пойманная раньше другой (или единственная). Рук нет - false.</summary>
        public bool TryGetOldestHand(out ChainedSuitSlot slot)
        {
            slot = ChainedSuitSlot.LeftHand;
            var left = m_Bonds[(int)ChainedSuitSlot.LeftHand];
            var right = m_Bonds[(int)ChainedSuitSlot.RightHand];

            if (!left.IsHeld && !right.IsHeld)
            {
                return false;
            }

            slot = !right.IsHeld || (left.IsHeld && left.Order < right.Order) ? ChainedSuitSlot.LeftHand : ChainedSuitSlot.RightHand;
            return true;
        }

        /// <summary>За что держит эта лебёдка.</summary>
        public bool TryGetSlot(IWinchHold hold, out ChainedSuitSlot slot)
        {
            for (int i = 0; i < m_Bonds.Length; i++)
            {
                if (m_Bonds[i].IsHeld && m_Bonds[i].Hold == hold)
                {
                    slot = (ChainedSuitSlot)i;
                    return true;
                }
            }

            slot = ChainedSuitSlot.LeftHand;
            return false;
        }

        /// <summary>Оковы освободились: цепь их лебёдки сматывается, лебёдку можно заводить снова.</summary>
        public void Free(ChainedSuitSlot slot)
        {
            var hold = m_Bonds[(int)slot].Hold;
            m_Bonds[(int)slot] = default;
            hold?.Release();
        }

        /// <summary>На привязи: точка, дальше которой (по полу от выхода цепи) корень не уходит. Не на привязи - сама точка.</summary>
        public Vector3 Clamp(Vector3 point)
        {
            if (!TryGetLeash(out var anchor, out float radius))
            {
                return point;
            }

            var offset = point - anchor;
            offset.y = 0f;

            if (offset.magnitude <= radius)
            {
                return point;
            }

            var clamped = anchor + offset.normalized * radius;
            clamped.y = point.y;
            return clamped;
        }

        /// <summary>Сколько метров по полу ещё можно отойти от выхода цепи, стоя в point (меньше нуля - за краем). Не на привязи - бесконечно.</summary>
        public float Room(Vector3 point)
        {
            if (!TryGetLeash(out var anchor, out float radius))
            {
                return float.PositiveInfinity;
            }

            var offset = point - anchor;
            offset.y = 0f;
            return radius - offset.magnitude;
        }

        /// <summary>Выход цепи лебёдки, которая держит эти оковы. Не держит - false.</summary>
        public bool TryGetAnchor(ChainedSuitSlot slot, out Vector3 anchor)
        {
            var hold = m_Bonds[(int)slot].Hold;
            anchor = hold != null ? hold.Anchor : Vector3.zero;
            return hold != null;
        }

        public bool TryGetLeash(out Vector3 anchor, out float radius)
        {
            anchor = Vector3.zero;
            radius = 0f;

            if (!IsLeashed)
            {
                return false;
            }

            var hand = IsHeld(ChainedSuitSlot.LeftHand) ? ChainedSuitSlot.LeftHand : ChainedSuitSlot.RightHand;
            var bond = m_Bonds[(int)hand];

            if (bond.Hold == null)
            {
                return false;
            }

            anchor = bond.Hold.Anchor;
            // Цепь длиной L от выхода на высоте над запястьем dy пускает по полу на корень из (L^2 - dy^2).
            float rise = anchor.y - Point(hand).position.y;
            float length = bond.Hold.ChainLength;
            radius = Mathf.Max(bond.Radius, Mathf.Sqrt(Mathf.Max(0f, length * length - rise * rise)));
            return true;
        }

        private bool TryHand(Vector3 from, System.Func<ChainedSuitSlot, bool> isFree, out ChainedSuitSlot slot)
        {
            slot = ChainedSuitSlot.LeftHand;
            bool leftFree = isFree(ChainedSuitSlot.LeftHand);
            bool rightFree = isFree(ChainedSuitSlot.RightHand);

            if (!leftFree && !rightFree)
            {
                return false;
            }

            // Со своей стороны от точки удержания: справа от неё - правая рука. Та уже на цепи - ничего.
            if (m_HoldPoint != null)
            {
                var side = from - m_HoldPoint.position;
                slot = Vector3.Dot(side, m_HoldPoint.right) >= 0f ? ChainedSuitSlot.RightHand : ChainedSuitSlot.LeftHand;
                return isFree(slot);
            }

            if (leftFree && rightFree)
            {
                float left = (Point(ChainedSuitSlot.LeftHand).position - from).sqrMagnitude;
                float right = (Point(ChainedSuitSlot.RightHand).position - from).sqrMagnitude;
                slot = left <= right ? ChainedSuitSlot.LeftHand : ChainedSuitSlot.RightHand;
                return true;
            }

            slot = leftFree ? ChainedSuitSlot.LeftHand : ChainedSuitSlot.RightHand;
            return true;
        }

        private struct Bond
        {
            public bool IsHeld;
            public IWinchHold Hold;
            public float Radius;
            public int Order;
        }
    }
}
