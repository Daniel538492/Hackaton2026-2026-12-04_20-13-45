using UnityEngine;
using UnityEngine.InputSystem;

namespace SantaHeist
{
    /// Akcje pod klawiszem E: kradzież, chowanie się, oddanie prezentów, ucieczka kominem.
    [RequireComponent(typeof(FPSController))]
    public class PlayerInteraction : MonoBehaviour
    {
        public float reach = 2.5f;

        public string Prompt { get; private set; }
        public HideSpot HiddenIn { get; private set; }

        /// Czy gracz w kryjówce patrzy przez szparę w drzwiach (w stronę pokoju).
        public bool LooksOutOfHideSpot
        {
            get
            {
                if (HiddenIn == null) return false;
                var a = fps.cameraPivot.forward;
                var b = HiddenIn.transform.forward;
                a.y = 0f;
                b.y = 0f;
                return Vector3.Angle(a, b) < 55f && Mathf.Abs(Vector3.SignedAngle(Vector3.up, fps.cameraPivot.up, fps.cameraPivot.right)) < 50f;
            }
        }

        FPSController fps;
        bool inGiftZone, inChimney;

        void Awake() => fps = GetComponent<FPSController>();

        public void ResetState()
        {
            HiddenIn = null;
            inGiftZone = false;
            inChimney = false;
            Prompt = null;
        }

        void Update()
        {
            Prompt = null;
            var gm = GameManager.I;
            if (gm == null || gm.State != GameState.Playing || gm.Paused) return;
            var kb = Keyboard.current;
            bool use = kb != null && kb.eKey.wasPressedThisFrame;

            if (HiddenIn != null)
            {
                Prompt = "E – wyjdź z kryjówki";
                if (use) Unhide();
                return;
            }

            var cam = fps.cameraPivot;
            if (Physics.Raycast(cam.position, cam.forward, out var hit, reach,
                    ~(1 << HouseNav.IgnoreRaycastLayer), QueryTriggerInteraction.Ignore))
            {
                var item = hit.collider.GetComponentInParent<Stealable>();
                if (item != null && !item.delivered)
                {
                    Prompt = $"E – ukradnij: {item.DisplayName}" + (gm.IsOnList(item.itemId) ? "" : "  (spoza listy)");
                    if (use) gm.Steal(item);
                    return;
                }

                var hide = hit.collider.GetComponentInParent<HideSpot>();
                if (hide != null)
                {
                    Prompt = "E – schowaj się";
                    if (use) Hide(hide);
                    return;
                }
            }

            if (inGiftZone && !gm.Delivered)
            {
                Prompt = gm.DeliveringBirchRod
                    ? "E – połóż rózgę pod choinką"
                    : $"E – zostaw prezenty pod choinką ({gm.ToDeliver.Count})";
                if (use) gm.Deliver();
                return;
            }

            if (inChimney)
            {
                if (!gm.Delivered)
                {
                    if (!gm.DeliveringBirchRod)
                        Prompt = "Komin zamknięty – najpierw zostaw prezenty pod choinką!";
                    return;
                }
                int left = gm.ListRemaining;
                Prompt = "E – ucieknij kominem" + (left > 0 ? $"  (brakuje {left} z listy)" : "  (lista kompletna!)");
                if (use) gm.ExitHouse();
            }
        }

        void Hide(HideSpot spot)
        {
            Resident.NotifyPlayerHiding(spot);
            HiddenIn = spot;
            fps.SetHidden(true, spot.hidePoint.position, spot.transform.forward, spot.FrontDistance() + 0.12f);
            Sfx.Play(Sfx.Creak, spot.transform.position, 0.4f);
        }

        void Unhide()
        {
            var spot = HiddenIn;
            HiddenIn = null;
            fps.SetHidden(false, spot.exitPoint.position, spot.transform.forward);
        }

        public void ForceUnhide()
        {
            if (HiddenIn != null) Unhide();
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<GiftDropZone>()) inGiftZone = true;
            if (other.GetComponent<ChimneyExit>()) inChimney = true;
        }

        void OnTriggerExit(Collider other)
        {
            if (other.GetComponent<GiftDropZone>()) inGiftZone = false;
            if (other.GetComponent<ChimneyExit>()) inChimney = false;
        }
    }
}
