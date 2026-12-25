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
   std::printf(failures ? "%d failure(s)\n" : "plugin message tests: all passed\n", failures);
   return failures ? 1 : 0;
}
