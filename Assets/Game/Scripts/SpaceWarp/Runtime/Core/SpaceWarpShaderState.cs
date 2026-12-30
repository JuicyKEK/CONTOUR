using UnityEngine;

namespace Game.Scripts.SpaceWarp.Core
{
    /// <summary>Глобальные параметры шейдера SpaceWarp.hlsl. Действуют на всё, что рисуется после вызова.</summary>
    public static class SpaceWarpShaderState
    {
        private static readonly int WorldToZoneId = Shader.PropertyToID("_SpaceWarpWorldToZone");
        private static readonly int ZoneToWorldId = Shader.PropertyToID("_SpaceWarpZoneToWorld");
        private static readonly int ZoneId = Shader.PropertyToID("_SpaceWarpZone");
        private static readonly int TwistId = Shader.PropertyToID("_SpaceWarpTwist");
        private static readonly int TwistRampId = Shader.PropertyToID("_SpaceWarpTwistRamp");
        private static readonly int CurlId = Shader.PropertyToID("_SpaceWarpCurl");
        private static readonly int BendXId = Shader.PropertyToID("_SpaceWarpBendX");
        private static readonly int BendYId = Shader.PropertyToID("_SpaceWarpBendY");
        private static readonly int SqueezeId = Shader.PropertyToID("_SpaceWarpSqueeze");
        private static readonly int LeanId = Shader.PropertyToID("_SpaceWarpLean");
        private static readonly int BowId = Shader.PropertyToID("_SpaceWarpBow");
        private static readonly int CameraId = Shader.PropertyToID("_SpaceWarpCamera");
        private static readonly int CameraAxisId = Shader.PropertyToID("_SpaceWarpCameraAxis");
        private static readonly int CameraTurnId = Shader.PropertyToID("_SpaceWarpCameraTurn");

        public static void Apply(in SpaceWarpField field, in Matrix4x4 worldToZone, in Matrix4x4 zoneToWorld)
        {
            Shader.SetGlobalMatrix(WorldToZoneId, worldToZone);
            Shader.SetGlobalMatrix(ZoneToWorldId, zoneToWorld);
            Shader.SetGlobalVector(ZoneId, field.Zone);
            Shader.SetGlobalVector(TwistId, field.Twist);
            Shader.SetGlobalVector(TwistRampId, field.TwistRamp);
            Shader.SetGlobalVector(CurlId, field.Curl);
            Shader.SetGlobalVector(BendXId, field.BendX);
            Shader.SetGlobalVector(BendYId, field.BendY);
            Shader.SetGlobalVector(SqueezeId, field.Squeeze);
            Shader.SetGlobalVector(LeanId, field.Lean);
            Shader.SetGlobalVector(BowId, field.Bow);
            Shader.SetGlobalVector(CameraId, field.Camera);
            Shader.SetGlobalVector(CameraAxisId, field.CameraAxis);
            Shader.SetGlobalVector(CameraTurnId, field.CameraTurn);
        }

        /// <summary>Мир прямой: сила 0, остальное шейдер не читает.</summary>
        public static void Clear()
        {
            Shader.SetGlobalVector(ZoneId, Vector4.zero);
        }
    }
}
