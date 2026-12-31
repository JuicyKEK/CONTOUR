using System;
using UnityEngine;

namespace Game.Scripts.PlayerHands.Runtime.Data
{
    /// <summary>
    /// Поза пальцев: насколько согнут каждый палец (0 - прямой, 1 - сжат в кулак) и где у этой позы место, которым рука
    /// касается предмета.
    /// </summary>
    [Serializable]
    public struct HandShape
    {
        [Range(-0.2f, 1.2f)] public float Index;
        [Range(-0.2f, 1.2f)] public float Middle;
        [Range(-0.2f, 1.2f)] public float Ring;
        [Range(-0.2f, 1.2f)] public float Pinky;
        [Range(-0.2f, 1.2f)] public float Thumb;
        [Tooltip("Насколько большой палец заведён под ладонь, напротив остальных, градусы.")]
        [Range(-30f, 90f)] public float ThumbIn;
        [Tooltip("Насколько большой палец отведён вниз от ладони, градусы.")]
        [Range(-30f, 90f)] public float ThumbDown;
        [Tooltip("Насколько пальцы разведены, градусы между соседними.")]
        [Range(-5f, 15f)] public float Spread;
        [Tooltip("Место касания от запястья, м: x - в сторону большого пальца, y - к тыльной стороне, z - к пальцам.")]
        public Vector3 Contact;

        public HandShape(float index, float middle, float ring, float pinky, float thumb, float thumbIn, float thumbDown, float spread, Vector3 contact)
        {
            Index = index;
            Middle = middle;
            Ring = ring;
            Pinky = pinky;
            Thumb = thumb;
            ThumbIn = thumbIn;
            ThumbDown = thumbDown;
            Spread = spread;
            Contact = contact;
        }

        public static HandShape Lerp(in HandShape from, in HandShape to, float t)
        {
            return new HandShape(
                Mathf.Lerp(from.Index, to.Index, t),
                Mathf.Lerp(from.Middle, to.Middle, t),
                Mathf.Lerp(from.Ring, to.Ring, t),
                Mathf.Lerp(from.Pinky, to.Pinky, t),
                Mathf.Lerp(from.Thumb, to.Thumb, t),
                Mathf.Lerp(from.ThumbIn, to.ThumbIn, t),
                Mathf.Lerp(from.ThumbDown, to.ThumbDown, t),
                Mathf.Lerp(from.Spread, to.Spread, t),
                Vector3.Lerp(from.Contact, to.Contact, t));
        }
    }
}