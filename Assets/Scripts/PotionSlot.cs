using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class PotionSlot : XRSocketInteractor
{
    public string acceptedTag;
    public Color snapColor = Color.green;
    public AudioClip snapSound;

    public override bool CanSelect(UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable interactable)
    {
        return base.CanSelect(interactable) && interactable.transform.CompareTag(acceptedTag);
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);

        var rend = args.interactableObject.transform.GetComponent<Renderer>();
        if (rend != null)
            rend.material.color = snapColor;

        if (snapSound != null)
            AudioSource.PlayClipAtPoint(snapSound, transform.position);
    }
}
