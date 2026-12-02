using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        public void OpenRelationsPanel() => OpenPeopleWorkspace("relations", w=>BuildRelationsContent(w));

        private void BuildRelationsContent(Window w, bool personal=false)
        {
            var saved=S.SavedConversationContacts().ToArray();
            var savedIds=new System.Collections.Generic.HashSet<string>(saved.Select(p=>p.Id));
            var people=saved.Concat(S.Contacts().Where(p=>!savedIds.Contains(p.Id))).ToArray();
            var board=SocialBody(w,"FriendshipOrbit");
            var header=Ui.Row(board,42,6).Anchor(0,1,1,1,0,-45,0,0);
            Ui.Size(Ui.Label(header,"<b>" + GameText.Translate("我的亲疏圈") + "</b>",25),174,42);
            Ui.Size(Ui.Label(header,GameText.Format("已认识 {0} 人", saved.Length),18,color:Ui.Dim),122,42);
            for(int k=0;k<FriendshipOrbitView.Thresholds.Length;k++)
            {
                int value=FriendshipOrbitView.Thresholds[k];
                string color=ColorUtility.ToHtmlStringRGB(FriendshipOrbitView.Inks[k]);
                Ui.Size(Ui.Label(header,$"<color=#{color}>■</color> {GameText.Translate(Npcs.LevelName(value))}",16),102,42);
            }
            Ui.Size(Ui.Rect(header,"Space"),0,40,1);
            var mask=Ui.Rect(board,"Viewport").Anchor(0,0,1,1,0,91,0,51);
            mask.gameObject.AddComponent<RectMask2D>();
            var orbit=Ui.Rect(mask,"Orbits").Fill().gameObject.AddComponent<FriendshipOrbitView>();
            Ui.Size(Ui.Button(header,"−",()=>orbit.ScaleBy(1/1.35f,Vector2.zero)),46,39);
            var zoom=Ui.Size(Ui.Label(header,"100%",18,TextAnchor.MiddleCenter),66,40);
            Ui.Size(Ui.Button(header,"+",()=>orbit.ScaleBy(1.35f,Vector2.zero)),46,39);
            Ui.Size(Ui.Button(header,GameText.Translate("全景"),orbit.ResetView),91,39);
            var footer=SocialCard(board,"Selection").Anchor(0,0,1,0,0,0,0,-83);
            var face=Ui.Rect(footer,"Face").Anchor(0,.5f,0,.5f,14,-31,-75,-31);
            var name=Ui.Label(footer,"",21);name.fontStyle=FontStyle.Bold;
            name.rectTransform.Anchor(0,.46f,.24f,1,86,0,10,2);
            var role=Ui.Label(footer,"",17,color:Ui.Dim);
            role.rectTransform.Anchor(0,0,.24f,.5f,86,5,10,0);
            var level=Ui.Label(footer,"",21,color:Ui.Accent);
            level.rectTransform.Anchor(.25f,0,.41f,1,0,0,4,0);
            var next=Ui.Label(footer,"",18);
            next.rectTransform.Anchor(.42f,.4f,.76f,1,0,0,4,3);
            var fill=Ui.Bar(footer,0,Ui.ButtonHot,220,9);
            ((RectTransform)fill.transform.parent).Anchor(.42f,.22f,.68f,.22f,0,0,0,-9);
            ContactInfo selected=null;
            var action=SocialAction(footer,GameText.Translate("在通讯录中查看"),UiIcon.Contacts,()=>{
                if(selected==null)return;
                if(!savedIds.Contains(selected.Id)){OpenCityPersonProfile(selected.Id);return;}
                _contactSel=selected.Id;_contactGroup=0;_contactSearch="";
                if(personal) OpenMyPanel(MyPage.Contacts);else OpenContactsPanel();
                var addressBook = personal ? _myWindow : _navigation["people"].Window;
                if (addressBook != null) RevealContact(addressBook, selected.Id);
            },true);
            action.GetComponent<RectTransform>().Anchor(1,.5f,1,.5f,-213,-23,12,-23);
            Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(w.Content);
            orbit.Initialize(people,_contactSel,PortraitForPerson,CircleSprite(),S.Outfit.Id,p=>{
                selected=p;Ui.Clear(face);
                action.interactable=p!=null;
                if(p==null){name.text=GameText.Translate("还没有认识的人");return;}
                _contactSel=p.Id;SocialFace(face,p.Id);name.text=GameText.Translate(p.Name);role.text=ProfileRoleText(p.Role);
                level.text=GameText.Format("交情 {0}　{1}", p.Level, GameText.Translate(Npcs.LevelName(p.Level)));
                int target=(p.Level/20+1)*20;
                next.text = target <= 80
                    ? GameText.Format("再积累 {0} 点成为{1}", target - p.Level, GameText.Translate(Npcs.LevelName(target)))
                    : GameText.Translate("已达到挚友");
                fill.rectTransform.anchorMax=new Vector2(p.Level/100f,1);
                action.GetComponentInChildren<Text>().text=GameText.Translate(savedIds.Contains(p.Id) ? "在通讯录中查看" : "人物资料");
            }, z=>zoom.text=Mathf.RoundToInt(z*100)+"%");
        }
    }
}
