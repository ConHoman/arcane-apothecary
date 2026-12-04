using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class PotionSlot : XRSocketInteractor
{
    public string acceptedTag;
    public Color snapColor = Color.green;
    public float flashDuration = 1f;
    public AudioClip snapSound;
    [Tooltip("A bonus slot (the golden potion's stand): not one of the 25 needed to win, and it never " +
             "throws other potions back.")]
    public bool isBonus;

    public override bool CanSelect(UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable interactable)
    {
        return base.CanSelect(interactable) && interactable.transform.CompareTag(acceptedTag);
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);

        StartCoroutine(FlashBottle(args.interactableObject.transform));

        // One soft buzz in the hand that placed it = "yes"
        var bottle = args.interactableObject.transform.GetComponent<PotionBottle>();
        if (bottle != null)
            bottle.Buzz(0.5f, 0.15f);

        if (snapSound != null)
            AudioSource.PlayClipAtPoint(snapSound, transform.position);
    }

    // Tint every visible part of the bottle (glass, liquid, lid), then restore the original colors.
    // A coroutine is a function that can pause ("yield") and resume later - here, wait 1 second mid-function.
    IEnumerator FlashBottle(Transform bottle)
    {
        var originals = new List<(Material mat, Color color)>();

        foreach (var rend in bottle.GetComponentsInChildren<Renderer>())
        {
            if (!rend.enabled) continue; // skip the hidden graybox cylinder

            foreach (var mat in rend.materials)
            {
                originals.Add((mat, mat.color));
                mat.color = new Color(snapColor.r, snapColor.g, snapColor.b, mat.color.a); // keep glass transparency
            }
        }

        yield return new WaitForSeconds(flashDuration);

        foreach (var (mat, color) in originals)
        {
            if (mat != null)
                mat.color = color;
        }
    }
}
