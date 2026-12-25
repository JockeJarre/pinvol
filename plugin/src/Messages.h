// license:GPLv3+
//
// PinVolLink: the messages this plugin sends to PinVol, built without any Windows call so they can be
// tested anywhere (tools/test-plugin.sh). Text is UTF-16, as PinVol's mailslot expects.
//
//   table start <pid>|<path>|<title>
//   table end <pid>
#pragma once

#include <cstdint>
#include <string>

namespace PinVolLink
{

inline std::u16string Digits(uint32_t v)
{
   std::u16string s;
   do
   {
      s.insert(s.begin(), (char16_t)(u'0' + v % 10));
      v /= 10;
   } while (v != 0);
   return s;
}

// A path can't hold '|' on Windows; the title can (PinVol reads everything after the second '|').
// Line breaks and NULs would only confuse a reader, so they become spaces.
inline std::u16string Clean(const std::u16string& s)
{
   std::u16string r = s;
   for (auto& c : r)
      if (c == u'\r' || c == u'\n' || c == u'\0')
         c = u' ';
   return r;
}

inline std::u16string StartMessage(uint32_t pid, const std::u16string& path, const std::u16string& title)
{
   return u"table start " + (pid ? Digits(pid) : std::u16string()) + u"|" + Clean(path) + u"|" + Clean(title);
}

inline std::u16string EndMessage(uint32_t pid)
{
   return pid ? u"table end " + Digits(pid) : std::u16string(u"table end");
}

// The table name for the title: the file name without folder and extension
inline std::u16string FileStem(const std::u16string& path)
{
   size_t slash = path.find_last_of(u"\\/");
   std::u16string name = slash == std::u16string::npos ? path : path.substr(slash + 1);
   size_t dot = name.find_last_of(u'.');
   if (dot != std::u16string::npos && dot > 0)
      name = name.substr(0, dot);
   return name;
}

} // namespace PinVolLink
