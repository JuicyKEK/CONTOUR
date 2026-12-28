using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Какая из картинок убийства мелькнёт в этот раз: случайная, но не та, что в прошлый.
    /// </summary>
    public static class NpcKillPicturePicker
    {
        // После убийства сцена загружается заново, поэтому память - вне её. Имя, а не сама текстура: её бы это не дало выгрузить.
        private static string s_LastName;

        /// <returns>Та же картинка, но её Texture - выбранная.</returns>
        public static NpcKillPicture Pick(NpcKillPicture picture)
        {
            int extraCount = picture.MoreTextures?.Length ?? 0;
            var picked = picture.Texture;
            int count = 0;

            for (int i = -1; i < extraCount; i++)
            {
                var texture = i < 0 ? picture.Texture : picture.MoreTextures[i];

                if (texture == null || texture.name == s_LastName)
                {
                    continue;
                }

                count++;

                if (Random.Range(0, count) == 0)
                {
                    picked = texture;
                }
            }

            s_LastName = picked != null ? picked.name : null;
            picture.Texture = picked;
            return picture;
        }
    }
}
