#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Demo;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class MenuFilmTests
    {
        [Test] public void VisitorsUseThreeJokesAndLeaveAnEmptyLane()
        {
            var a=new FlybyDeck(4322);
            var b=new FlybyDeck(4322);
            var expected=new[]{"Я потерял бананы","Здесь кто-нибудь есть?","Кирбал меньше"};
            var state=Random.state;
            string previous=null;
            int action=-1;
            var pairs=new bool[3,3];
            var texts=new string[3];
            var motions=new Greeting[3];
            bool companion=false;
            for(int i=0;i<120;i++)
            {
                var pass=a.Draw();
                Assert.AreEqual(pass,b.Draw());
                Assert.AreNotEqual(previous,pass.Caption);
                Assert.AreNotEqual(action,(int)pass.Gesture);
                Assert.IsTrue(expected.Contains(pass.Caption));
                pairs[(int)pass.Gesture,System.Array.IndexOf(expected,pass.Caption)]=true;
                if(pass.Companion)companion=true;
                previous=texts[i%3]=pass.Caption;
                action=(int)(motions[i%3]=pass.Gesture);
                if(i%3==2)
                {
                    Assert.AreEqual(3,texts.Distinct().Count());
                    Assert.AreEqual(3,motions.Distinct().Count());
                }
                foreach(var size in new[]{new Vector2(1024,768),new Vector2(1920,1080),new Vector2(3440,1440)})
                {
                    float scale=OaTheme.Scale(size.x,size.y,i%2==0?1.1f:.8f);
                    float width=size.x/scale,height=size.y/scale;
                    for(int step=0;step<=20;step++)
                    {
                        var bounds=pass.Bounds(width,height,.05f*step);
                        Assert.Greater(bounds.xMin,Mathf.Max(0,(width-1920)/2)+630);
                        Assert.LessOrEqual(bounds.xMax,width+.01f);
                        if(step==0 || step==20)Assert.IsTrue(bounds.yMax<=0 || bounds.yMin>=height);
                    }
                }
            }
            Assert.IsTrue(companion);
            foreach(bool present in pairs)Assert.IsTrue(present);
            Assert.AreEqual(state,Random.state);
        }

        [UnityTest] public IEnumerator AnimatedMainMenuHonoursPauseAndReleasesAllVisitors()
        {
            if(Application.isBatchMode)Assert.Ignore("Interactive Game View required");
            yield return Open(true,false);
            var view=Object.FindAnyObjectByType<AurelisView>();
            var parade=view.Parade;
            Assert.True(view.AtMenu && parade.Mounted);
            var epoch=view.Clock.Now;
            var lens=view.GetComponent<Camera>();
            int original=lens.cullingMask;
            for(int i=0;i<90 && parade.Fraction<.36f;i++)parade.Tick(.1f);
            yield return null;
            Assert.True(parade.Active);
            Assert.IsTrue(view.Clock.Paused);
            Assert.AreEqual(epoch,view.Clock.Now);
            var stage=GameObject.Find("Камера • попутчики").GetComponent<Camera>();
            Assert.AreEqual(0,stage.cullingMask&lens.cullingMask);
            var film=GameObject.Find("Попутчики").GetComponent<RawImage>();
            Assert.False(film.raycastTarget);
            Assert.AreSame(film.texture,stage.targetTexture);
            var line=film.GetComponentsInChildren<Text>().Single();
            Assert.AreEqual(parade.CurrentLine,line.text);
            Assert.False(line.raycastTarget);
            Assert.False(film.GetComponent<CanvasGroup>().blocksRaycasts);
            Assert.IsTrue(GameObject.Find("Continue").GetComponent<Button>().IsInteractable());
            var lead=GameObject.Find("Патруль • Чип");
            var wrist=lead.GetComponentsInChildren<Transform>().Single(x=>x.name=="RightHand");
            var before=wrist.position;
            for(int i=0;i<5;i++)parade.Tick(.113f);
            Assert.Greater(Vector3.Distance(before,wrist.position),.001f);
            string said=parade.CurrentLine;
            for(int i=0;i<96 && parade.Active;i++)parade.Tick(.115f);
            Assert.False(parade.Active);
            Assert.IsFalse(stage.enabled);
            Assert.False(film.gameObject.activeSelf);
            for(int i=0;i<136 && !parade.Active;i++)parade.Tick(.125f);
            Assert.IsTrue(parade.Active);
            Assert.AreNotEqual(said,parade.CurrentLine);
            var target=stage.targetTexture;
            view.SettingsMenu();
            yield return null;yield return null;
            Assert.False(parade.Mounted);
            Assert.IsTrue(stage==null && target==null && lead==null);
            Assert.AreEqual(original,lens.cullingMask);
            view.MainMenu();yield return null;
            Assert.True(parade.Mounted);
            view.PlayWorld();yield return null;yield return null;
            Assert.False(parade.Mounted);
            Assert.IsNull(GameObject.Find("Попутчики"));
            Assert.IsNull(GameObject.Find("Патруль • Чип"));
        }
    }
}
#endif
