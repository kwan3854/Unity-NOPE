// Same static state as ReloadProbe, but compiled into a package assembly (com.probe.pkgplain, asmdef ProbePkgPlain).
using System;

namespace ProbePkgPlain
{
    public static class PkgStatics
    {
        public static int Counter;
        public static event Action Evt;
        static void Handler() { }

        public static string OnPlay()
        {
            Counter++;
            Evt += Handler;
            return "ProbePkgPlain\tcounter=" + Counter + "\tsubscribers=" + (Evt == null ? 0 : Evt.GetInvocationList().Length);
        }
    }
}
