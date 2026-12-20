using UnityEngine;

namespace MRP.Runtime
{
    /// <summary>Base común de los rigs de cada modo.</summary>
    public abstract class VRRig : MonoBehaviour
    {
        public Transform TrackingSpace { get; protected set; }
        /// <summary>Transform del centro de los ojos (origen de la mirada y del audio).</summary>
        public Transform Head { get; protected set; }
        public abstract string ModeName { get; }
        public abstract bool Has6DoF { get; }
        public abstract void Recenter();
        public virtual void ApplyQuality() { }
        public virtual string RenderSummary() => "";
        /// <summary>¿Se puede aplicar la calibración en vivo en este modo?</summary>
        public virtual bool SupportsLiveCalibration => false;
        public virtual void ApplyCalibration() { }
        /// <summary>Caminar en el sitio (solo en modos 3DoF con mundo virtual). null si no hay.</summary>
        public WalkInPlace Walk { get; protected set; }

        protected static void PlaceTrackingSpace(Transform space, Transform head)
        {
            // Gira el espacio de tracking para que la cabeza mire a +Z (hacia las ventanas) y la
            // lleva al punto de inicio de la habitación a la altura de ojos configurada.
            Vector3 local = head.localPosition;
            Vector3 fwd = head.localRotation * Vector3.forward;
            float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            Quaternion q = Quaternion.Euler(0, -yaw, 0);
            space.rotation = q;
            Vector3 target = new Vector3(0, Settings.EyeHeight, 0);
            space.position = target - q * local;
        }
    }
}
