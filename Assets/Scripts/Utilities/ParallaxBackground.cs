using System.Collections.Generic;
using UnityEngine;

public class ParallaxBackground : MonoBehaviour
{
    public Vector3 Velocity;
    public GameObject PrimaryLayer;
    public GameObject SecondaryLayer;
    public int BaseLayerIndex;

    public Vector3 InitialPos;
    public Vector3 FinalPos;

    void Start()
    {
        float minX = 0, maxX = 0, minY = 0, maxY = 0;

        if(!SecondaryLayer.activeSelf) { SecondaryLayer.SetActive(true); }
        var spriteList = PrimaryLayer.GetComponentsInChildren<SpriteRenderer>();

        foreach(var sprite in spriteList)
        {
            var spriteWidth = sprite.bounds.size.x / 2;
            var spriteHeight = sprite.bounds.size.y / 2;

            var leftX = sprite.transform.localPosition.x - spriteWidth;
            var rightX = sprite.transform.localPosition.x + spriteWidth;
            var topY = sprite.transform.localPosition.y + spriteHeight;
            var botY = sprite.transform.localPosition.y - spriteHeight;

            if(leftX < minX) { minX = leftX; }
            if(rightX > maxX) { maxX = rightX; }
            if(topY > maxY) { maxY = topY; }
            if(botY < minY) { minY = botY; }

            sprite.sortingOrder += BaseLayerIndex;
        }

        foreach(var secondarySprite in SecondaryLayer.GetComponentsInChildren<SpriteRenderer>())
        {
            secondarySprite.sortingOrder += BaseLayerIndex;
        }

        coverTarget = transform.parent != null ? transform.parent : transform;
        baseScale = coverTarget.localScale;
        CoverScreen();

        InitialPos = transform.localPosition;

        var signX = Velocity.x == 0 ? 0 : Mathf.Sign(Velocity.x);
        var signY = Velocity.y == 0 ? 0 : Mathf.Sign(Velocity.y);

        FinalPos = InitialPos + new Vector3(signX * (maxX - minX), signY * (maxY - minY), 0);
        SecondaryLayer.transform.localPosition = PrimaryLayer.transform.localPosition - (FinalPos - InitialPos);

        //TODO: Add update listener to main controller
    }

    private Transform coverTarget;
    private Vector3 baseScale;
    private int coveredWidth, coveredHeight;

    //The scrolling pattern is sized for 16:9; on a wider screen it is scaled up to still cover the whole picture.
    //Redone whenever the window changes (full screen, a new resolution), or black shows at the edges.
    private void CoverScreen()
    {
        coveredWidth = Screen.width; coveredHeight = Screen.height;
        var coverScale = Mathf.Max(1f, ((float)Screen.width / Mathf.Max(1, Screen.height)) / (16f / 9f));
        coverTarget.localScale = baseScale * (coverScale * 1.02f);   //a little extra so no thin line shows at an edge
    }

    void Update()
    {
        if(Screen.width != coveredWidth || Screen.height != coveredHeight) { CoverScreen(); }

        var nextPosition = transform.localPosition + Velocity * Time.deltaTime;

        if((Mathf.Sign(Velocity.x) > 0 && nextPosition.x > FinalPos.x) || (Mathf.Sign(Velocity.x) < 0 && nextPosition.x < FinalPos.x)) {
            nextPosition = new Vector3(InitialPos.x, nextPosition.y, 0);
        }
        if((Mathf.Sign(Velocity.y) > 0 && nextPosition.y > FinalPos.y) || (Mathf.Sign(Velocity.y) < 0 && nextPosition.y < FinalPos.y)) {
            nextPosition = new Vector3(nextPosition.x, InitialPos.y, 0);
        }

        transform.localPosition = nextPosition;
    }

    void OnDestroy() {
        //Remove update listener from main controller
    }
}