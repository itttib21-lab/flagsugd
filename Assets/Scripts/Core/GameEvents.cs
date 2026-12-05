using System;

namespace ToiletCity
{
    public static class GameEvents
    {
        public static event Action<string> Notice;

        public static void ShowNotice(string message)
        {
            Notice?.Invoke(message);
        }
    }
}
