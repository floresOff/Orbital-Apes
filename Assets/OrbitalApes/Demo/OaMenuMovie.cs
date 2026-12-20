using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace OrbitalApes.Demo
{
    // One decoder for the visible home stack. A page may be replaced during
    // preparation (resize, options, navigation) without restarting the film.
    internal sealed class OaMenuMovie
    {
        VideoPlayer player;
        RawImage screen;
        Texture still;
        bool firstFrame, failed;
        double due;

        public void Present(RawImage image, bool motion, Texture fallback)
        {
            if(!still) still=Resources.Load<Texture2D>("SelenaGate") ?? fallback;
            screen=image;
            image.raycastTarget=false;
            image.texture=still;
            if(!motion || Application.isBatchMode || failed)
            {
                Stop();
                return;
            }
            if(player)
            {
                if(firstFrame && player.texture) image.texture=player.texture;
                return;
            }

            // Let the menu fade in on the cover frame. Skipping straight to
            // the space centre does not have to open a decoder.
            if(due==0)due=Time.unscaledTimeAsDouble+.38;
        }

        public void Tick()
        {
            if(player)
            {
                if(firstFrame && screen && player.texture && player.texture!=screen.texture)
                    screen.texture=player.texture;
                return;
            }
            if(!screen || Time.unscaledTimeAsDouble<due ||
               (!Application.isEditor && !Application.isFocused))return;
            var root=new GameObject("Селена • заставка");
            root.transform.SetParent(screen.canvas.rootCanvas.transform,false);
            player=root.AddComponent<VideoPlayer>();
            player.playOnAwake=false;
            player.source=VideoSource.Url;
            player.url=Application.streamingAssetsPath+"/SelenaDrift.webm";
            player.audioOutputMode=VideoAudioOutputMode.None;
            player.renderMode=VideoRenderMode.APIOnly;
            player.waitForFirstFrame=true;
            player.timeUpdateMode=VideoTimeUpdateMode.UnscaledGameTime;
            player.isLooping=true;
            player.sendFrameReadyEvents=true;
            player.frameReady+=Show;
            player.errorReceived+=Fallback;
            player.Play();
        }

        public void Focus(bool active)
        {
            if(!player)return;
            if(active)player.Play();
            else player.Pause();
        }

        void Show(VideoPlayer source,long frame)
        {
            if(source!=player || !source.texture)return;
            firstFrame=true;
            source.frameReady-=Show;
            source.sendFrameReadyEvents=false;
            if(screen)screen.texture=source.texture;
        }

        void Fallback(VideoPlayer source,string detail)
        {
            if(source!=player)return;
            if(screen)screen.texture=still;
            failed=true;
            Stop();
        }

        public void Stop()
        {
            if(player)
            {
                player.frameReady-=Show;
                player.errorReceived-=Fallback;
                player.Stop();
                Object.Destroy(player.gameObject);
            }
            firstFrame=false;
            due=0;
            player=null;
            screen=null;
        }
    }
}
