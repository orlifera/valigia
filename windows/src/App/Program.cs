using System;
using Kit;

namespace Valigia;

static class Program
{
    [STAThread]
    static int Main() => Host.Run("Valigia", Host.Quit);
}
