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
#include <vector>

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

// The table from VPX's command line: the argument after -play / -Play / /play (Popper, VPin Studio and the
// Migration Wizard's shortcut start VPX that way). Quotes are allowed; empty when there is none.
inline std::u16string TableFromCommandLine(const std::u16string& cmd)
{
   std::vector<std::u16string> args;
   std::u16string cur;
   bool inQuote = false, any = false;
   for (char16_t c : cmd)
   {
      if (c == u'"') { inQuote = !inQuote; any = true; continue; }
      if (!inQuote && (c == u' ' || c == u'\t'))
      {
         if (any || !cur.empty()) args.push_back(cur);
         cur.clear(); any = false;
         continue;
      }
      cur += c;
   }
   if (any || !cur.empty()) args.push_back(cur);
   auto lower = [](std::u16string s) { for (auto& c : s) if (c >= u'A' && c <= u'Z') c = (char16_t)(c - u'A' + u'a'); return s; };
   for (size_t i = 0; i + 1 < args.size(); ++i)
   {
      std::u16string a = lower(args[i]);
      if (a == u"-play" || a == u"/play")
      {
         std::u16string t = args[i + 1];
         std::u16string l = lower(t);
         if (l.size() > 4 && l.compare(l.size() - 4, 4, u".vpx") == 0)
            return t;
      }
   }
   return {};
}

inline bool SameIgnoreCase(const std::u16string& a, const std::u16string& b)
{
   if (a.size() != b.size()) return false;
   for (size_t i = 0; i < a.size(); ++i)
   {
      char16_t x = a[i], y = b[i];
      if (x >= u'A' && x <= u'Z') x = (char16_t)(x - u'A' + u'a');
      if (y >= u'A' && y <= u'Z') y = (char16_t)(y - u'A' + u'a');
      if (x != y) return false;
   }
   return true;
}

// VPX gives GetTableInfo's path in the ANSI code page: a character outside it (a letter from another script, an
// emoji) comes back as '_'. Is `ansi` the same path as `real` (the wide command-line spelling) once that is
// allowed for? Case is ignored. A '_' (or '?') in `ansi` stands for one character of `real` that is outside
// ASCII (a surrogate pair counts as one); an ASCII character has to match as it is.
inline bool SameModuloReplacement(const std::u16string& real, const std::u16string& ansi)
{
   auto fold = [](char16_t c) { return (c >= u'A' && c <= u'Z') ? (char16_t)(c - u'A' + u'a') : c; };
   size_t i = 0, j = 0;
   while (i < real.size() && j < ansi.size())
   {
      char16_t r = real[i], a = ansi[j];
      if (fold(r) == fold(a))
      {
         ++i; ++j;
         continue;
      }
      if ((a == u'_' || a == u'?') && r >= 0x80)
      {
         bool pair = r >= 0xD800 && r <= 0xDBFF && i + 1 < real.size() && real[i + 1] >= 0xDC00 && real[i + 1] <= 0xDFFF;
         i += pair ? 2 : 1;
         ++j;
         continue;
      }
      return false;
   }
   return i == real.size() && j == ansi.size();
}

} // namespace PinVolLink
