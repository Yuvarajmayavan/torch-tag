// The row under the weapon card: build a new gun in Gun Studio, or change or delete one of your own.
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        GameObject studioRow; RectTransform newGun; GameObject editGun, delGun; Text newTxt, delTxt; float delSure;

        void BuildStudio(Transform menuT)
        {
            studioRow = new GameObject("studio", typeof(RectTransform)); studioRow.transform.SetParent(menuT, false);
            var r = studioRow.GetComponent<RectTransform>(); r.anchorMin = r.anchorMax = new Vector2(0, .5f); r.anchoredPosition = new Vector2(290, -352); r.sizeDelta = new Vector2(460, 84);
            var c = new Vector2(.5f, .5f);
            newTxt = Btn(studioRow.transform, "GUN STUDIO", c, Vector2.zero, new Vector2(460, 84), () => g.MyGuns.Open(), true); newTxt.fontSize = 32;
            newGun = newTxt.transform.parent.GetComponent<RectTransform>();
            var e = Btn(studioRow.transform, "EDIT", c, new Vector2(80, 0), new Vector2(140, 84), () => g.MyGuns.Open(g.Weapon.IdOf(g.Weapon.Cur))); e.fontSize = 28; editGun = e.transform.parent.gameObject;
            delTxt = Btn(studioRow.transform, "DELETE", c, new Vector2(230, 0), new Vector2(140, 84), DeleteTap); delTxt.fontSize = 26; delGun = delTxt.transform.parent.gameObject;
            var er = editGun.GetComponent<RectTransform>(); er.anchoredPosition = new Vector2(10, 0);
            var dr = delGun.GetComponent<RectTransform>(); dr.anchoredPosition = new Vector2(160, 0);
            RefreshStudio();
        }
        void DeleteTap()
        {
            // two taps, so a gun is never lost by accident
            if (Time.unscaledTime > delSure) { delSure = Time.unscaledTime + 3; delTxt.text = "SURE?"; Sfx.I.Play("tap", .8f); return; }
            delSure = 0; g.MyGuns.Delete(g.Weapon.IdOf(g.Weapon.Cur)); Sfx.I.Play("dryfire", .8f); RefreshMenu();
        }
        void RefreshStudio()
        {
            if (!studioRow || g.Weapon == null) return;
            bool mine = g.Weapon.Count > 0 && g.Weapon.Mine(g.Weapon.Cur);
            studioRow.SetActive(!(skinStrip && skinStrip.activeSelf));
            editGun.SetActive(mine); delGun.SetActive(mine); delTxt.text = "DELETE"; delSure = 0;
            newTxt.text = mine ? "+ NEW" : "GUN STUDIO"; newTxt.fontSize = mine ? 28 : 32;
            newGun.sizeDelta = new Vector2(mine ? 160 : 460, 84); newGun.anchoredPosition = new Vector2(mine ? -150 : 0, 0);
        }
    }
}
