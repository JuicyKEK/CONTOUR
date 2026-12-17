using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Interfaces;
using GBS;
using GBS.Steps;
using UnityEngine;

namespace Game.Scripts.InputController.Story
{
    /// <summary>
    /// Игрок по эту сторону стены и не видит участок на ней (например проём): ни одна точка участка не в кадре его
    /// камеры или загорожена. Для подмены за спиной игрока - "когда он обернётся, то увидит". Участок - прямоугольник
    /// в плоскости стены: центр, нормаль в сторону, где должен быть игрок, полуширина и полувысота. Игрок ближе к
    /// плоскости, чем Min Distance (стоит в проёме), или по другую сторону - условие не выполнено.
    /// Кадр и загороженность - PlayerSightCheck.CanPlayerSee по сетке точек участка. Проверка - каждый кадр; условие
    /// должно держаться For Seconds подряд: после переноса игрока (загрузка, чекпоинт) камера догоняет его на кадр позже.
    /// </summary>
    [Serializable, GBSMenu("Player/Not Sees Area")]
    public class PlayerNotSeesArea : GBSCondition
    {
        [Tooltip("Центр участка в координатах мира (например середина проёма на плоскости стены со стороны игрока).")]
        [SerializeField] private Vector3 m_Center;

        [Tooltip("Нормаль стены в сторону, где должен быть игрок (в комнату). Берётся без вертикальной части.")]
        [SerializeField] private Vector3 m_Normal = Vector3.back;

        [Tooltip("Полуширина (вдоль стены) и полувысота участка, м.")]
        [SerializeField] private Vector2 m_HalfSize = new(0.5f, 1f);

        [Tooltip("На сколько метров игрок должен отойти от плоскости стены в свою сторону: стоит в проёме - не считается.")]
        [SerializeField, Min(0f)] private float m_MinDistance = 0.3f;

        [Tooltip("Точек по ширине и по высоте участка (сетка, края включены).")]
        [SerializeField, Range(2, 8)] private int m_Grid = 4;

        [Tooltip("Сколько секунд подряд игрок должен не видеть участок. 0 - не видит сейчас.")]
        [SerializeField, Min(0f)] private float m_ForSeconds = 0.3f;

        public PlayerNotSeesArea()
        {
        }

        public PlayerNotSeesArea(Vector3 center, Vector3 normal, Vector2 halfSize, float minDistance, int grid, float forSeconds)
        {
            m_Center = center;
            m_Normal = normal;
            m_HalfSize = halfSize;
            m_MinDistance = minDistance;
            m_Grid = grid;
            m_ForSeconds = forSeconds;
        }

        public override UniTask WaitAsync(GBSConditionContext context, CancellationToken token)
        {
            var locator = context.Story.Resolve<IPlayerLocator>();

            if (locator == null)
            {
                Debug.LogWarning("[Story] Player/Not Sees Area: на сцене нет IPlayerLocator - условие не выполнится.");
                return UniTask.Never(token);
            }

            float metSince = -1f;

            Func<bool> predicate = () =>
            {
                if (!IsMet(locator.PlayerTransform))
                {
                    metSince = -1f;
                    return false;
                }

                if (metSince < 0f)
                {
                    metSince = Time.time;
                }

                return Time.time - metSince >= m_ForSeconds;
            };

            if (predicate())
            {
                return UniTask.CompletedTask;
            }

            return UniTask.WaitUntil(predicate, cancellationToken: token);
        }

        /// <summary>
        /// Игрок с нужной стороны стены, не ближе Min Distance к ней, и ни одна точка участка ему не видна.
        /// </summary>
        public bool IsMet(Transform player)
        {
            if (player == null)
            {
                return false;
            }

            var normal = m_Normal;
            normal.y = 0f;

            if (normal.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            normal.Normalize();

            if (Vector3.Dot(player.position - m_Center, normal) < m_MinDistance)
            {
                return false;
            }

            var along = Vector3.Cross(Vector3.up, normal);
            int grid = Mathf.Max(2, m_Grid);

            for (int i = 0; i < grid; i++)
            {
                float u = Mathf.Lerp(-1f, 1f, i / (float)(grid - 1));

                for (int j = 0; j < grid; j++)
                {
                    float v = Mathf.Lerp(-1f, 1f, j / (float)(grid - 1));
                    var point = m_Center + along * (u * m_HalfSize.x) + Vector3.up * (v * m_HalfSize.y);

                    if (PlayerSightCheck.CanPlayerSee(point, null, player))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
