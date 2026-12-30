using System.Collections.Generic;
using Batuta.Domain;

namespace Batuta.Application
{
    // Where the key presses go: the focused game, or one window in the background.
    public interface IKeyOutput
    {
        // Whether keys would reach the game right now.
        bool CanSend();

        // Physical keys, by the character printed on them. Each call returns false when the
        // system refused the input.
        bool Press(char[] keys);
        bool Release(char[] keys);
        bool Shift(bool down);
    }

    // The engine's sense of time. The app gives it the system's clock; the tests give it one that
    // jumps ahead instead of waiting, so what they measure does not depend on the scheduler.
    public interface IClock
    {
        double NowMs { get; }

        // May return early: whoever waits for a moment checks the time again afterwards.
        void Sleep(int milliseconds);

        // Lets a moment far shorter than a millisecond pass, where a sleep would overshoot.
        void Spin();

        // Bracket the playing of a song, when short sleeps have to stay short.
        void Begin();
        void End();
    }

    public interface ISongStore
    {
        string Location { get; }
        IList<Song> LoadAll();

        // Gives the song an Id on its first save.
        void Save(Song song);
        void Delete(Song song);
    }

    public interface ISettingsStore
    {
        AppSettings Load();
        void Save(AppSettings settings);
    }
}
