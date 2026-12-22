// The character screen: choose who you are, put your own face on, give friends' faces to the story crew, and the face scan.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace TorchTag
{
    public partial class Hud
    {
        GameObject hero, faceBox; readonly Image[] heTile = new Image[7]; readonly RawImage[] heFace = new RawImage[7]; Text heName, heJob, heFaceTxt, heNote, faceHint, faceTitle; GameObject heRemove, heWear; Text heWearTxt; RawImage faceView; FaceNet faceNet; Image faceRing; int heroAt; FaceScan faceScan; bool castMode; Text castTxt; FacePic fresh; GameObject keepBox; float noteT; int hePic = 7;
        // the story crew: who speaks (Line.who) and which fighter that is
        public static readonly string[] CastOf = { "kabir", "meera", "arjun", "vix", null, "ghost", "major", null, null, null };
        public static int SlotOf(string id) => FighterData.IndexOf(id);

        void BuildHero()
        {
            hero = Panel("hero", new Color(0, 0, 0, 0)); var t = hero.transform; Side(t, false, 1200, .78f); Band(t, true, 180, .55f); Band(t, false, 330, .75f);
            Btn(t, "BACK", new Vector2(0, 1), new Vector2(150, -78), new Vector2(230, 84), () => Show("menu")).fontSize = 28; Label(t, "CHARACTER", 58, Color.white, new Vector2(0, 1), new Vector2(560, -78), new Vector2(560, 72), TextAnchor.MiddleLeft);
            for (int i = 0; i < 7; i++)
            {
                int k = i; var b = Glass(t, new Vector2(0, 0), new Vector2(122 + i * 192, 122), new Vector2(180, 212), new Color(.05f, .04f, .09f, .84f)); Slide(b, new Vector2(0, -60), .02f * i); heTile[i] = b; heFace[i] = Raw(b.transform, null, new Vector2(.5f, 1), new Vector2(0, -86), new Vector2(160, 160)); Label(b.transform, FighterData.Names[i], 23, Color.white, new Vector2(.5f, 0), new Vector2(0, 24), new Vector2(170, 30), TextAnchor.MiddleCenter, true); Tap(b, () => PickHero(k));
            }
            /* right: who this is, and the face */
            var R = new Vector2(1, .5f); heName = Label(t, "", 92, Color.white, R, new Vector2(-400, 330), new Vector2(680, 110), TextAnchor.MiddleLeft); heJob = Label(t, "", 25, Sun, R, new Vector2(-400, 264), new Vector2(680, 36), TextAnchor.MiddleLeft, true);
            var box = Glass(t, R, new Vector2(-400, 20), new Vector2(680, 400), new Color(.05f, .035f, .09f, .84f)); Slide(box, new Vector2(140, 0), .05f); heFaceTxt = Label(box.transform, "", 32, Color.white, new Vector2(.5f, 1), new Vector2(0, -44), new Vector2(620, 44), TextAnchor.MiddleLeft); heNote = Label(box.transform, "", 22, Dim, new Vector2(.5f, 1), new Vector2(0, -100), new Vector2(620, 66), TextAnchor.UpperLeft, true);
            Btn(box.transform, "SCAN FACE", new Vector2(.5f, 0), new Vector2(-160, 196), new Vector2(300, 112), () => OpenFace(), true).fontSize = 36; Btn(box.transform, "FROM GALLERY", new Vector2(.5f, 0), new Vector2(160, 196), new Vector2(300, 112), () => { Scan().Pick(FaceFor()); }).fontSize = 28;
            heWearTxt = Btn(box.transform, "", new Vector2(.5f, 0), new Vector2(-160, 70), new Vector2(300, 92), () => { Loadout.WearFace = !Loadout.WearFace; RefreshHero(); }); heWearTxt.fontSize = 25; heWear = heWearTxt.transform.parent.gameObject; var rm = Btn(box.transform, "REMOVE FACE", new Vector2(.5f, 0), new Vector2(160, 70), new Vector2(300, 92), () => { FacePic.Keep(castMode ? heroAt : -1, null); Note("REMOVED FROM THIS PHONE"); RefreshHero(); }); rm.fontSize = 25; heRemove = rm.transform.parent.gameObject;
            var cb = Btn(t, "", R, new Vector2(-400, -238), new Vector2(680, 88), () => { castMode = !castMode; RefreshHero(); }); cb.fontSize = 25; castTxt = cb; hero.SetActive(false);

            /* the scan */
            faceBox = Panel("face", new Color(.02f, .012f, .045f, .93f)); var f = faceBox.transform; faceTitle = Label(f, "", 54, Color.white, new Vector2(.5f, 1), new Vector2(0, -76), new Vector2(1500, 70)); var mask = Img(f, "mask", TT.SPlainDisc, Color.white, Mid, Mid, new Vector2(0, 6), new Vector2(720, 720)); mask.gameObject.AddComponent<Mask>().showMaskGraphic = false; faceView = Raw(mask.transform, null, Mid, Vector2.zero, new Vector2(1280, 720)); faceView.color = Color.white; faceView.maskable = true;
            var ng = new GameObject("net", typeof(RectTransform)); ng.transform.SetParent(mask.transform, false); ng.GetComponent<RectTransform>().sizeDelta = new Vector2(1280, 720); faceNet = ng.AddComponent<FaceNet>(); faceNet.color = new Color(1f, .72f, .3f, 1); faceNet.raycastTarget = false;
            Img(f, "ringbg", TT.SRing, new Color(1, 1, 1, .16f), Mid, Mid, new Vector2(0, 6), new Vector2(770, 770)); faceRing = Img(f, "ring", TT.SRing, Sun, Mid, Mid, new Vector2(0, 6), new Vector2(770, 770)); faceRing.type = Image.Type.Filled; faceRing.fillMethod = Image.FillMethod.Radial360; faceRing.fillOrigin = 2; faceRing.fillAmount = 0;
            var hb = Glass(f, new Vector2(.5f, 0), new Vector2(0, 112), new Vector2(760, 96), new Color(.03f, .03f, .06f, .9f)); faceHint = Label(hb.transform, "", 38, Color.white, Mid, Vector2.zero, new Vector2(740, 80)); Btn(f, "CANCEL", new Vector2(0, 1), new Vector2(160, -78), new Vector2(250, 84), () => CloseFace()).fontSize = 28; Btn(f, "FROM GALLERY", new Vector2(1, .5f), new Vector2(-250, 0), new Vector2(380, 104), () => { CloseFace(); Scan().Pick(FaceFor()); }).fontSize = 28;
            Label(f, "GOOD LIGHT FROM THE FRONT\nNO GLASSES, NO CAP\nHAIR OFF THE FOREHEAD\nMOUTH CLOSED", 25, Dim, new Vector2(0, .5f), new Vector2(330, 0), new Vector2(560, 200), TextAnchor.MiddleLeft, true); Label(f, "ADULTS ONLY, AND ONLY WITH THEIR OK. THE PHOTO STAYS ON THIS PHONE; ONLY FRIENDS IN YOUR ROOM SEE THE FACE.", 19, Dim, new Vector2(.5f, 0), new Vector2(0, 36), new Vector2(1700, 28), TextAnchor.MiddleCenter, true); faceBox.SetActive(false);
            /* keep or again */
            keepBox = Panel("keep", new Color(0, 0, 0, 0)); var kt = keepBox.transform; Side(kt, false, 1200, .8f); Label(kt, "THIS IS YOU", 96, Color.white, R, new Vector2(-400, 190), new Vector2(680, 120), TextAnchor.MiddleLeft); Label(kt, "Turn the fighter with your finger and look from every side.", 26, Dim, R, new Vector2(-400, 96), new Vector2(680, 70), TextAnchor.UpperLeft, true); Btn(kt, "KEEP IT", R, new Vector2(-400, -30), new Vector2(680, 142), () => KeepFace(true), true).fontSize = 54; Btn(kt, "TRY AGAIN", R, new Vector2(-400, -178), new Vector2(680, 104), () => { KeepFace(false); OpenFace(); }); Btn(kt, "NO, GO BACK", R, new Vector2(-400, -298), new Vector2(680, 90), () => KeepFace(false)).fontSize = 26; keepBox.SetActive(false);
        }
        string FaceFor() => castMode ? FighterData.Names[heroAt] : Mp.MyName;
        FaceScan Scan() { if (!faceScan) { faceScan = g.gameObject.AddComponent<FaceScan>(); faceScan.OnFace = GotFace; faceScan.OnSay = s => { Note(s); if (Sfx.I) Sfx.I.Play("dryfire", .6f); }; } return faceScan; }
        void Note(string s) { heNote.text = s; heNote.color = Sun; noteT = 5; }
        void PickHero(int k) { heroAt = k; if (!castMode) { Loadout.Fighter = FighterData.Ids[k]; } RefreshHero(); if (g.Stage) g.Stage.Emote("me", FighterData.Female(FighterData.Ids[k]) ? "fTalkSure" : "nod"); if (Sfx.I) Sfx.I.Play("draw", .5f, 1.1f); }
        void RefreshHero()
        {
            if (!hero) return; if (!castMode) heroAt = FighterData.IndexOf(Loadout.Fighter); string id = FighterData.Ids[heroAt]; var face = FacePic.Get(castMode ? heroAt : -1); bool cov = FighterData.Covered(id); heName.text = FighterData.Names[heroAt]; heJob.text = FighterData.Jobs[heroAt];
            heFaceTxt.text = castMode ? "A FRIEND'S FACE FOR " + FighterData.Names[heroAt] : "YOUR FACE"; if (noteT <= 0) { heNote.color = Dim; heNote.text = cov ? "Ghost wears a mask, so a face doesn't show on this fighter." : castMode ? (face != null ? "This face speaks to you in the story." : "Scan a friend or pick their photo: they become part of the story.") : face != null ? "Your face is on every fighter, and friends see it in the lobby." : "Scan your face once and every fighter looks like you."; }
            heRemove.SetActive(face != null); heWear.SetActive(face != null && !castMode); heWearTxt.text = Loadout.WearFace ? "FACE: ON" : "FACE: OFF"; castTxt.text = castMode ? "BACK TO MY OWN FIGHTER" : "PUT FRIENDS INTO THE STORY";
            for (int i = 0; i < 7; i++) { bool on = i == heroAt; heTile[i].color = on ? new Color(.86f, .25f, .22f, .9f) : new Color(.05f, .04f, .09f, .84f); heTile[i].transform.GetChild(0).GetComponent<Image>().color = on ? new Color(1f, .8f, .5f, .95f) : Rim; } hePic = 0;
            if (!Application.isPlaying) for (int i = 0; i < 7; i++) heFace[i].texture = Portraits.Get(FighterData.Ids[i], null); Dress(face);
        }
        // the fighter on the stage, with this face
        void Dress(FacePic face) { if (!g.Stage) return; string id = FighterData.Ids[heroAt]; var p = new Stage.Person { key = "me", me = true, name = "", fighter = id, face = castMode || Loadout.WearFace || ReferenceEquals(face, fresh) && fresh != null ? face : null, gun = castMode ? (id == "kabir" ? "pistol" : id == "meera" ? "spectre" : id == "arjun" ? "goliath" : id == "vix" ? "smg" : "rifle") : Loadout.Gun(0), skin = castMode ? 0 : Skins.Of(Loadout.Gun(0)) }; g.Stage.People(new System.Collections.Generic.List<Stage.Person> { p }); }
        void OpenFace() { if (FighterData.Covered(FighterData.Ids[heroAt]) && castMode) { Note("GHOST WEARS A MASK. CHOOSE SOMEONE ELSE"); return; } faceTitle.text = castMode ? "SCAN YOUR FRIEND FOR " + FighterData.Names[heroAt] : "SCAN YOUR FACE"; FadeIn(faceBox, true); faceBox.transform.SetAsLastSibling(); Scan().Open(FaceFor()); if (Sfx.I) Sfx.I.Play("radio_on", .6f); }
        void CloseFace() { if (faceScan) faceScan.Close(); faceBox.SetActive(false); }
        void GotFace(FacePic f)
        {
            CloseFace(); if (!hero.activeSelf && !keepBox.activeSelf) return; fresh = f; f.name = FaceFor(); if (Sfx.I) { Sfx.I.Play("confirm", 1); Sfx.I.Play("waveclear", .6f); } hero.SetActive(false); FadeIn(keepBox, true); if (FighterData.Covered(FighterData.Ids[heroAt])) { heroAt = 0; Loadout.Fighter = "seven"; } if (g.Stage) g.Stage.Look(StageView.Face); Dress(f);
        }
        void KeepFace(bool yes)
        {
            if (yes && fresh != null) { FacePic.Keep(castMode ? heroAt : -1, fresh); if (!castMode) Loadout.WearFace = true; if (Sfx.I) Sfx.I.Play("victory", .8f); TT.Vibrate(40); } fresh = null; keepBox.SetActive(false); Show("hero"); if (yes) { Note("SAVED. " + (castMode ? "THEY ARE IN THE STORY NOW" : "THIS IS YOU IN EVERY MODE")); if (g.Stage) g.Stage.Emote("me", FighterData.Female(FighterData.Ids[heroAt]) ? "fCheer" : "cheer4"); }
        }
        void TickHero(float dt)
        {
            // the small pictures are made one at a time, so opening this screen never stops the game
            if (hero && hero.activeSelf && hePic < 7 && Time.frameCount % 3 == 0) { int i = hePic++; heFace[i].texture = Portraits.Get(FighterData.Ids[i], castMode ? FacePic.Get(i) : Loadout.WearFace ? FacePic.Mine : null); }
            if (noteT > 0) { noteT -= dt; if (noteT <= 0 && hero.activeSelf) RefreshHero(); } if (!faceBox || !faceBox.activeSelf || !faceScan) return; var w = faceScan.Web; faceHint.text = faceScan.Hint; faceHint.color = faceScan.Hold > 0 ? Sun : Color.white; faceRing.fillAmount = Mathf.MoveTowards(faceRing.fillAmount, Mathf.Clamp01(faceScan.Hold), dt * 2.4f);
            if (w && w.width > 32)
            {
                // the camera picture may lie on its side; shown like a mirror
                faceView.texture = w; faceView.enabled = true; int a = faceScan.Angle; bool side = a == 90 || a == 270; float asp = side ? w.height / (float)w.width : w.width / (float)w.height; float h = 720 * (asp < 1 ? 1 / asp : 1), wd = h * asp; var r = faceView.rectTransform; r.sizeDelta = side ? new Vector2(h, wd) : new Vector2(wd, h); r.localRotation = Quaternion.Euler(0, 0, -a); r.localScale = side ? new Vector3(1, w.videoVerticallyMirrored ? 1 : -1, 1) : new Vector3(-1, w.videoVerticallyMirrored ? -1 : 1, 1);
                faceNet.rectTransform.sizeDelta = new Vector2(wd, h);
            }
            else faceView.enabled = false; faceNet.enabled = faceScan.HasFace; if (faceScan.HasFace) faceNet.Set(faceScan.Pts, faceScan.PicW, faceScan.PicH, faceScan.Hold);
        }
    }
}
