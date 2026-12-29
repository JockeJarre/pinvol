// license:GPLv3+
// Tests for the PinVolLink message builder (runs on the build machine: tools/test-plugin.sh)
#include <cstdio>
#include <string>
#include "Messages.h"

using namespace PinVolLink;

static int failures = 0;

static std::string Narrow(const std::u16string& s)
{
   std::string r;
   for (char16_t c : s)
      r += c < 128 ? (char)c : '?';
   return r;
}

static void Check(const char* what, const std::u16string& got, const std::u16string& want)
{
   if (got != want)
   {
      ++failures;
      std::printf("FAIL %s\n  got:  %s\n  want: %s\n", what, Narrow(got).c_str(), Narrow(want).c_str());
   }
}

int main()
{
   Check("start", StartMessage(4242, u"C:\\Tables\\Dark (1986).vpx", u"Dark (1986)"), u"table start 4242|C:\\Tables\\Dark (1986).vpx|Dark (1986)");
   Check("start, no pid", StartMessage(0, u"C:\\T\\a.vpx", u""), u"table start |C:\\T\\a.vpx|");
   Check("start, line breaks", StartMessage(7, u"C:\\T\\a.vpx", u"A\r\nB"), u"table start 7|C:\\T\\a.vpx|A  B");
   Check("end", EndMessage(4242), u"table end 4242");
   Check("end, no pid", EndMessage(0), u"table end");
   Check("digits", Digits(0), u"0");
   Check("digits big", Digits(4294967295u), u"4294967295");
   Check("stem", FileStem(u"C:\\Tables\\Batman [The Dark Knight] (Stern 2008).vpx"), u"Batman [The Dark Knight] (Stern 2008)");
   Check("stem, no ext", FileStem(u"C:\\T\\noext"), u"noext");
   Check("stem, dots", FileStem(u"C:\\T\\Mass Effect 1.0.4.vpx"), u"Mass Effect 1.0.4");
   Check("stem, unicode", FileStem(u"C:\\T\\Caf\u00e9.vpx"), u"Caf\u00e9");
   Check("cmd play", TableFromCommandLine(u"\"C:\\vPinball\\VPinballX\\VPinballX_BGFX64.exe\" -minimized -play \"C:\\Tables\\Dark (1986).vpx\""), u"C:\\Tables\\Dark (1986).vpx");
   Check("cmd Play, PrefPath", TableFromCommandLine(u"VPinballX_BGFX64.exe -PrefPath \"C:\\vPinball\\VPinballX\\Settings\\10.9\" -ExtMinimized -Play \"C:\\T\\A.VPX\""), u"C:\\T\\A.VPX");
   Check("cmd /play no quotes", TableFromCommandLine(u"vpx.exe /play C:\\T\\b.vpx"), u"C:\\T\\b.vpx");
   Check("cmd edit only", TableFromCommandLine(u"vpx.exe -edit \"C:\\T\\b.vpx\""), u"");
   Check("cmd none", TableFromCommandLine(u"vpx.exe"), u"");
   Check("cmd play last", TableFromCommandLine(u"vpx.exe -play"), u"");
   if (!SameIgnoreCase(u"C:\\T\\Ab.vpx", u"c:\\t\\aB.VPX")) { ++failures; std::printf("FAIL same ignore case\n"); }
   auto Same = [&](const char* what, const std::u16string& real, const std::u16string& ansi, bool want) {
      if (SameModuloReplacement(real, ansi) != want) { ++failures; std::printf("FAIL modulo replacement: %s\n", what); }
   };
   Same("equal", u"C:\\T\\Cafe.vpx", u"c:\\t\\CAFE.vpx", true);
   Same("accent", u"C:\\T\\Caf\u00e9.vpx", u"C:\\T\\Caf_.vpx", true);
   Same("two letters", u"C:\\T\\\u0416\u0443k.vpx", u"C:\\T\\__k.vpx", true);
   Same("emoji pair is one", u"C:\\T\\A\U0001F600B.vpx", u"C:\\T\\A_B.vpx", true);
   Same("emoji pair is not two", u"C:\\T\\A\U0001F600B.vpx", u"C:\\T\\A__B.vpx", false);
   Same("'?' too", u"C:\\T\\Caf\u00e9.vpx", u"C:\\T\\Caf?.vpx", true);
   Same("underscore in both", u"C:\\T\\a_b.vpx", u"C:\\T\\a_b.vpx", true);
   Same("ascii is not a wildcard", u"C:\\T\\axb.vpx", u"C:\\T\\a_b.vpx", false);
   Same("other table", u"C:\\T\\Caf\u00e9.vpx", u"C:\\T\\Cas_.vpx", false);
   Same("shorter", u"C:\\T\\Caf\u00e9.vpx", u"C:\\T\\Caf.vpx", false);
   Same("longer", u"C:\\T\\Caf.vpx", u"C:\\T\\Caf_.vpx", false);
   std::printf(failures ? "%d failure(s)\n" : "plugin message tests: all passed\n", failures);
   return failures ? 1 : 0;
}
