using System;
using Cysharp.Threading.Tasks;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Убийство игрока: схватить (<see cref="Begin"/>) и сыграть анимацию убийства от первого лица, а если её нет - поедание
    /// (<see cref="Play"/>). Между ними бот сообщает о поимке сюжету (NpcController). Дальше - возврат к сохранению
    /// (<see cref="NpcDeathReturn"/>) или, если смерть показывает сюжет, бот сам успокаивается.
    /// </summary>
    public sealed class NpcPlayerKill
    {
        /// <summary>Общее действие убийства: поедание и звук анимации убийства, у которой нет своих дорожек.</summary>
        public const string EatKey = "Kill";

        /// <summary>
        /// Начатое убийство: где бот стоял, когда схватил игрока, и какой анимацией убивает.
        /// </summary>
        public readonly struct Kill
        {
            /// <summary>Убийство не вставая: бот остаётся на месте, игрока подтягивает к нему.</summary>
            public readonly bool IsSeated;
            /// <summary>Есть анимация от первого лица; нет - поедание.</summary>
            public readonly bool HasClip;
            public readonly NpcKillClip Clip;
            public readonly Transform Eye;
            public readonly Vector3 Position;
            public readonly Quaternion Rotation;

            public Kill(bool isSeated, bool hasClip, NpcKillClip clip, Transform eye, Vector3 position, Quaternion rotation)
            {
                IsSeated = isSeated;
                HasClip = hasClip;
                Clip = clip;
                Eye = eye;
                Position = position;
                Rotation = rotation;
            }
        }

        private readonly NpcController m_Npc;
        private readonly NpcBlackboard m_Blackboard;
        private readonly NpcPlayerHold m_Hold;
        private readonly NpcPose m_Pose;
        private readonly NpcClipAction m_ClipAction;
        private readonly NpcKillClipPicker m_ClipPicker;
        private readonly NpcAudioPlayer m_Audio;

        public NpcPlayerKill(NpcController npc, NpcBlackboard blackboard, NpcPlayerHold hold, NpcPose pose, NpcClipAction clipAction,
            NpcKillClipPicker clipPicker, NpcAudioPlayer audio)
        {
            m_Npc = npc;
            m_Blackboard = blackboard;
            m_Hold = hold;
            m_Pose = pose;
            m_ClipAction = clipAction;
            m_ClipPicker = clipPicker;
            m_Audio = audio;
        }

        /// <summary>Сколько раз бот убил игрока.</summary>
        public int Count { get; private set; }

        /// <summary>
        /// Выбрать анимацию и схватить игрока. isCapturing выключен - управление у игрока не отбирается, анимации от первого
        /// лица нет. chosenStates - отмеченные анимации убийства.
        /// </summary>
        public Kill Begin(bool isSeated, bool isCapturing, NpcAnimationProfileSO profile, string[] chosenStates)
        {
            Count++;
            m_Npc.LogDebug("убил игрока");

            NpcKillClip clip = default;
            Transform eye = null;
            bool hasClip = isCapturing && m_Hold.IsAvailable
                           && (isSeated
                               ? m_ClipPicker.TryPickReach(profile, out clip, out eye)
                               : m_ClipPicker.TryPick(profile, chosenStates, out clip, out eye));
            var self = m_Npc.transform;
            var kill = new Kill(isSeated, hasClip, clip, eye, self.position, self.rotation);

            if (isCapturing)
            {
                m_Hold.Capture();
            }

            return kill;
        }

        /// <summary>
        /// Сыграть начатое убийство.
        /// </summary>
        public void Play(Kill kill)
        {
            if (!kill.HasClip)
            {
                PlayEating(kill);
                return;
            }

            string state = kill.Clip.AnimatorState;
            m_Npc.PlayAction(state, 0f, NpcStateId.Perform);
            PlaySound(kill.Clip);
            m_Hold.SetClipPlaying(true);

            if (kill.IsSeated)
            {
                // Не вставая: бот не двигается (действие сняло позу на точке - он сразу встаёт в неё обратно), анимация -
                // плавным переходом из "тянет руки", вид игрока за ReachPullDuration переезжает в его глаза в ней, тело - под них.
                m_Pose.Set(kill.Position, kill.Rotation, 0f);
                m_Hold.AttachView(kill.Eye, m_Blackboard.Definition.ReachPullDuration);
                m_Npc.LogDebug($"убийство не вставая '{state}'");
            }
            else
            {
                // Убийство от первого лица, как на витрине: в этот же кадр бот стоит перед игроком лицом к нему, анимация
                // идёт с первого кадра без перехода, камера игрока - сразу в его глазах в ней.
                m_Hold.SnapToPlayer(kill.Clip.Distance);
                m_ClipAction.PlayFromStart(state);
                m_Hold.AttachView(kill.Eye);
                m_Npc.LogDebug($"убийство '{state}'");
            }

            PlayDarkness(kill.Clip);
            PlayPicture(kill.Clip);
        }

        /// <summary>
        /// Успокоиться через delay секунд после убийства - если сюжет за это время не дал боту другой команды.
        /// </summary>
        public async UniTaskVoid CalmDownAsync(float delay)
        {
            int killNumber = Count;
            await UniTask.Delay(TimeSpan.FromSeconds(delay), cancellationToken: m_Npc.destroyCancellationToken);

            // Пока бот "ел", сюжет мог дать ему другую команду - тогда её не перебиваем.
            var state = m_Npc.CurrentState;
            bool isEating = state == NpcStateId.Perform && (m_Blackboard.PerformKey == EatKey || m_Hold.IsClipPlaying.CurrentValue);
            bool isStillAfterThisKill = Count == killNumber && (isEating || state == NpcStateId.Idle || state == NpcStateId.Attack);

            if (m_Npc.isActiveAndEnabled && isStillAfterThisKill)
            {
                m_Npc.LoseInterest();
            }
        }

        /// <summary>
        /// Поедание: бот стоит над игроком с действием 'Kill', пока не придёт другая команда (или перезагрузка).
        /// </summary>
        private void PlayEating(Kill kill)
        {
            m_Npc.PlayAction(EatKey, 0f, NpcStateId.Perform);

            if (kill.IsSeated)
            {
                m_Pose.Set(kill.Position, kill.Rotation, 0f);
            }
        }

        /// <summary>
        /// Затемнение и виньетка по ходу анимации (игрок задыхается) - до затемнения перед возвратом к сохранению.
        /// </summary>
        private void PlayDarkness(NpcKillClip clip)
        {
            bool hasDarkness = clip.Darkness != null && clip.Darkness.length > 0;
            bool hasVignette = clip.Vignette != null && clip.Vignette.length > 0;

            if (!hasDarkness && !hasVignette)
            {
                return;
            }

            float until = clip.FadeAt > 0f ? clip.FadeAt : clip.Duration;
            NpcScreenFade.PlayDarknessAsync(clip.Darkness, clip.Vignette, until, m_ClipAction.StartTimer(clip.AnimatorState),
                m_Npc.destroyCancellationToken).Forget();
        }

        /// <summary>
        /// Картинка, которая мелькает по ходу анимации. Другая команда боту её убирает.
        /// </summary>
        private void PlayPicture(NpcKillClip clip)
        {
            if (!clip.Picture.IsSet)
            {
                return;
            }

            int serial = m_Npc.ActionSerial;
            NpcScreenFade.PlayPictureAsync(NpcKillPicturePicker.Pick(clip.Picture), m_ClipAction.StartTimer(clip.AnimatorState),
                () => m_ClipAction.IsInterrupted(serial), m_Npc.destroyCancellationToken).Forget();
        }

        /// <summary>
        /// Звук убийства: свои дорожки анимации; их нет - общее действие 'Kill' из профиля звуков.
        /// </summary>
        private void PlaySound(NpcKillClip clip)
        {
            if (NpcActionSound.HasAny(clip.Sounds))
            {
                m_Audio.PlayAction(clip.Sounds);
                return;
            }

            m_Npc.PlayAnimationSound(EatKey);
        }
    }
}
