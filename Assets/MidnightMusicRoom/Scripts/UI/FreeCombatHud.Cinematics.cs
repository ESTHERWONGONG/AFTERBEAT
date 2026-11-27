using UnityEngine;
namespace MidnightMusicRoom
{
    public sealed partial class FreeCombatHud
    {
        AfterbeatTitleVideoBackdrop departingTitleBackdrop;

        // Reuse the existing canvas, menu and keyboard routing. The movie is not another HUD.
        public void ShowStoryMovieMenu(bool paused,Transform movie)
        {
            mode=paused?"Paused":"Cinematic";
            var intro=movie?movie.GetComponent<StoryIntroVideoPresentation>():null;
            if(!paused&&intro&&intro.TitleTransitionActive)
            {
                // Keep the moving painting beneath the fade, with every menu action locked.
                MenuPage="";modal.SetActive(true);titlePage.Show(true);
                menuPanel.Show(null,latestSnapshot);
                departingTitleBackdrop=titlePage.GetComponentInChildren<AfterbeatTitleVideoBackdrop>(true);
            }
            else SetMenuPage(paused?"Paused":"");
            modal.transform.SetAsLastSibling();
            if(movie)movie.SetAsLastSibling();
            if(paused)modal.transform.SetAsLastSibling();
            var hidden=new FreeCombatHudSnapshot{Mode="Cinematic"};
            presentation?.Render(hidden);lesson?.Render(hidden);messages?.SetVisible(false);enemyHealth?.SetVisible(false);
        }

        public void FadeStoryTitleAudio(float amount)
        {
            if(departingTitleBackdrop)departingTitleBackdrop.SetDepartureFade(amount);
        }
    }
}
