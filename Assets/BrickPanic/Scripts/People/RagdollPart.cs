using UnityEngine;

namespace BrickPanic
{
    /// <summary>One body part of a person's ragdoll (added at runtime by Person).
    /// It passes its collisions to the owner, so hits on a fallen person still do damage.</summary>
    [DisallowMultipleComponent]
    public class RagdollPart : MonoBehaviour
    {
        public Person Owner { get; private set; }
        public Rigidbody Body { get; private set; }
        public Collider Col { get; private set; }
        /// <summary>Part of the person's total mass (0-1). Used to share out forces such as the tornado.</summary>
        public float Share { get; private set; }
        public bool IsHead { get; private set; }
        /// <summary>Hips, chest or head: only these take fall damage (a flailing arm does not).</summary>
        public bool IsCore { get; private set; }
        /// <summary>The hips: the one part that stands for the whole person (damage once, not once per part).</summary>
        public bool IsRoot { get; private set; }

        public void Init(Person owner, Collider col, float share, bool head, bool core, bool root)
        {
            Owner = owner; Col = col; Share = share; IsHead = head; IsCore = core; IsRoot = root;
        }

        public void SetBody(Rigidbody rb) { Body = rb; }

        void OnCollisionEnter(Collision c)
        {
            if (Owner != null) Owner.PartHit(this, c);
        }
    }
}
