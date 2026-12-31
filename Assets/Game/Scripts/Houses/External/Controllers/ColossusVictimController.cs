using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.Contracts;
using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.Core;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.Controllers
{
    /// <summary>
    /// Что рука колосса делает с игроком. Удар застал его вне укрытия - смерть. Сорвался и пролетел больше Fall Meters - рука
    /// ловит его, сжимает, темнота. Потом игра возвращается к последнему сохранению - так же, как после струи пара
    /// (ScaldDeathController). Пока игрока держит кто-то другой, колосс его не трогает.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(144)]
    [DisallowMultipleComponent]
    public class ColossusVictimController : MonoBehaviour, ISequence, IUpdateSequence
    {
        // Скачок по высоте за кадр больше этого - игрока перенесли (лифт, загрузка), а не уронили.
        private const float TeleportMeters = 2f;

        [SerializeField] private ColossusHandSettingsSO m_Settings;
        [Tooltip("Глаза игрока в скелете руки (кость PlayerEye).")]
        [SerializeField] private Transform m_PlayerEye;
        [Tooltip("Коробка дома по наружным стенам: рука ловит со стороны ближайшей стены.")]
        [SerializeField] private BoxCollider m_House;
        [Tooltip("Нет ядра игры с сохранениями (сцена запущена сама по себе) - перезагрузить сцену.")]
        [SerializeField] private bool m_ReloadSceneWithoutSave = true;

        [Inject] private IHousesPlayerPlace m_Place;
        [Inject] private IColossusHand m_Hand;
        [Inject(IsOptional = true)] private IPlayerCapture m_PlayerCapture;
        [Inject(IsOptional = true)] private IPlayerCheckpointService m_CheckpointService;

        private readonly CompositeDisposable m_Disposables = new();
        private float m_SupportHeight;
        private float m_LastHeight;
        private bool m_IsFalling;
        private bool m_IsHeld;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Hand.Impacted.Subscribe(OnImpacted).AddTo(m_Disposables);
            Land();
        }

        public void CustomUpdate()
        {
            if (m_IsHeld && m_Place.Player != null)
            {
                // Тело больше не падает: вид - в руке.
                m_Place.Player.VerticalVelocity = 0f;
                return;
            }

            // Оторвался здесь, а из коробки локации уже вылетел - рука всё равно ловит, иначе он падал бы вечно.
            bool isHere = m_Place.Player != null && (m_Place.IsInArea || m_IsFalling);

            if (!isHere || m_PlayerCapture == null || m_PlayerCapture.IsCaptured)
            {
                Land();
                return;
            }

            bool isTeleported = Mathf.Abs(m_Place.Feet.y - m_LastHeight) > TeleportMeters;
            m_LastHeight = m_Place.Feet.y;

            if (m_Place.Player.IsGrounded || isTeleported)
            {
                Land();
                return;
            }

            m_IsFalling = true;

            if (m_SupportHeight - m_Place.Feet.y > m_Settings.FallMeters)
            {
                CatchAsync(destroyCancellationToken).Forget();
            }
        }

        private void Land()
        {
            m_IsFalling = false;
            m_SupportHeight = m_Place.Feet.y;
            m_LastHeight = m_Place.Feet.y;
        }

        private void OnImpacted(ColossusTarget target)
        {
            if (m_PlayerCapture == null || m_PlayerCapture.IsCaptured || !m_Place.IsInArea || m_Place.IsSheltered ||
                Vector3.Distance(m_Place.Feet, target.Point) > m_Settings.KillRadius)
            {
                return;
            }

            CrushAsync(destroyCancellationToken).Forget();
        }

        private async UniTaskVoid CrushAsync(CancellationToken token)
        {
            m_PlayerCapture.Capture(null);
            Debug.Log($"[Colossus] игрок убит ударом у {m_Place.Feet}", this);
            await NpcScreenFade.FadeOutAsync(m_Settings.SlamFadeSeconds, token);
            await ReturnAsync(m_Settings.SlamDarkSeconds, token);
        }

        private async UniTaskVoid CatchAsync(CancellationToken token)
        {
            m_PlayerCapture.Capture(null);
            m_IsHeld = true;
            Debug.Log($"[Colossus] игрок сорвался, рука ловит у {m_Place.Feet}", this);

            if (m_Hand.TryCatch(m_Place.Feet, GetWallNormal(m_Place.Feet)))
            {
                m_PlayerCapture.AttachView(m_PlayerEye, m_Settings.CatchBlendSeconds);
                float untilFade = Mathf.Max(0f, m_Settings.CatchDarkAt - m_Settings.CatchFadeSeconds);
                await UniTask.Delay(TimeSpan.FromSeconds(untilFade), cancellationToken: token);
            }

            await NpcScreenFade.FadeOutAsync(m_Settings.CatchFadeSeconds, token);
            await ReturnAsync(m_Settings.CatchDarkSeconds, token);
        }

        private async UniTask ReturnAsync(float darkSeconds, CancellationToken token)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(darkSeconds), cancellationToken: token);

            if (m_CheckpointService != null)
            {
                m_CheckpointService.ReturnToLastSave();
            }
            else if (m_ReloadSceneWithoutSave)
            {
                NpcScreenFade.ReloadActiveScene();
            }
            else
            {
                Debug.LogWarning($"[Colossus] {name}: игрок погиб, но сохранений нет (сцена запущена без ядра игры).", this);
            }
        }

        /// <summary>Наружу от ближайшей к точке стены дома.</summary>
        private Vector3 GetWallNormal(Vector3 point)
        {
            var local = m_House.transform.InverseTransformPoint(point) - m_House.center;
            float outX = Mathf.Abs(local.x) - m_House.size.x * 0.5f;
            float outZ = Mathf.Abs(local.z) - m_House.size.z * 0.5f;
            var side = outX > outZ ? new Vector3(Mathf.Sign(local.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(local.z));
            return m_House.transform.TransformDirection(side);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
