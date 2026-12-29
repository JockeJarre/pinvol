// license:GPLv3+
//
// PinVolLink: a Visual Pinball X 10.9 plugin that tells PinVol (Ltek) which table is running, so PinVol
// applies that table's volume level whichever window is in front (B2S, PuP or DMD windows taking focus no
// longer switch levels), and knows at once when the table ends.
//
// It sends "table start <pid>|<path>|<title>" on game start, repeats it every 5 s while the table runs (a
// message sent while PinVol isn't running is lost, and VPin Studio restarts PinVol when it saves its
// settings), and sends "table end <pid>" on game end and when the plugin is unloaded. PinVol covers a
// crash by watching the process ID. Nothing happens if PinVol isn't there; mjr's PinVol ignores the
// messages. No settings.

#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>

#include <chrono>
#include <condition_variable>
#include <cstdio>
#include <mutex>
#include <string>
#include <thread>

#include "plugins/MsgPlugin.h"
#include "plugins/VPXPlugin.h"
#include "plugins/LoggingPlugin.h"
#include "Messages.h"

#define PINVOLLINK_VERSION "2026.12.29.49"
#define PVL_EXPORT extern "C" __declspec(dllexport)

namespace PinVolLink
{

static const MsgPluginAPI* msgApi = nullptr;
static VPXPluginAPI* vpxApi = nullptr;
static LoggingPluginAPI* loggingApi = nullptr;
static uint32_t endpointId = 0;
static unsigned int getVpxApiId = 0, onGameStartId = 0, onGameEndId = 0;

static std::mutex mtx;
static std::condition_variable cv;
static std::thread worker;
static bool stopping = false;
static bool running = false;            // a table is running
static std::u16string startMsg;         // what is repeated
static bool lastSendOk = true;          // log only when this changes
static std::u16string earlyPath;        // the table from VPX's command line, reported at load

static void Log(unsigned int level, const std::string& msg)
{
   if (loggingApi != nullptr)
      loggingApi->Log("PinVolLink", "", 0, level, msg.c_str());
}

static std::string Utf8(const std::u16string& s)
{
   if (s.empty())
      return {};
   int n = WideCharToMultiByte(CP_UTF8, 0, (LPCWCH)s.data(), (int)s.size(), nullptr, 0, nullptr, nullptr);
   std::string r(n, '\0');
   WideCharToMultiByte(CP_UTF8, 0, (LPCWCH)s.data(), (int)s.size(), r.data(), n, nullptr, nullptr);
   return r;
}

// VPX gives the table path in the ANSI code page
static std::u16string FromNative(const char* s)
{
   if (s == nullptr || *s == '\0')
      return {};
   int n = MultiByteToWideChar(CP_ACP, 0, s, -1, nullptr, 0);
   if (n <= 1)
      return {};
   std::u16string r(n - 1, u'\0');
   MultiByteToWideChar(CP_ACP, 0, s, -1, (LPWSTR)r.data(), n);
   return r;
}

// One message on PinVol's mailslot. False if PinVol isn't running (no mailslot) or the write failed.
static bool Send(const std::u16string& msg)
{
   HANDLE h = CreateFileW(L"\\\\.\\mailslot\\Pinscape.PinVol", GENERIC_WRITE, FILE_SHARE_READ, nullptr, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, nullptr);
   if (h == INVALID_HANDLE_VALUE)
      return false;
   DWORD written = 0;
   const DWORD bytes = (DWORD)(msg.size() * sizeof(char16_t));
   BOOL ok = WriteFile(h, msg.data(), bytes, &written, nullptr);
   CloseHandle(h);
   return ok && written == bytes;
}

static void SendLogged(const std::u16string& msg)
{
   bool ok = Send(msg);
   if (ok != lastSendOk)
   {
      lastSendOk = ok;
      Log(LPI_LVL_INFO, ok ? "PinVol is listening again" : "PinVol isn't running (or doesn't listen): the message is lost, it is sent again in 5 s");
   }
}

static void Worker()
{
   std::unique_lock lock(mtx);
   while (!stopping)
   {
      cv.wait_for(lock, std::chrono::seconds(5));
      if (stopping)
         break;
      if (running)
      {
         std::u16string msg = startMsg;
         lock.unlock();
         SendLogged(msg);
         lock.lock();
      }
   }
}

static void OnGameStart(const unsigned int, void*, void*)
{
   std::u16string path, title;
   if (vpxApi != nullptr)
   {
      VPXTableInfo info {};
      vpxApi->GetTableInfo(&info);
      path = FromNative(info.path);
   }
   if (path.empty())
   {
      Log(LPI_LVL_WARN, "game start without a table path: nothing sent");
      return;
   }
   // the same table as reported from the command line: keep that spelling, so PinVol sees one table.
   // VPX's path has '_' for characters outside the Windows code page, so those count as the same too.
   if (!earlyPath.empty() && (SameIgnoreCase(earlyPath, path) || SameModuloReplacement(earlyPath, path)))
      path = earlyPath;
   title = FileStem(path);
   std::u16string msg = StartMessage(GetCurrentProcessId(), path, title);
   {
      std::lock_guard lock(mtx);
      startMsg = msg;
      running = true;
   }
   bool ok = Send(msg);
   lastSendOk = ok;
   Log(LPI_LVL_INFO, Utf8(msg) + (ok ? "" : " (PinVol isn't running yet; sent again every 5 s)"));
}

static void SendEnd(const char* why)
{
   {
      std::lock_guard lock(mtx);
      if (!running)
         return;
      running = false;
   }
   std::u16string msg = EndMessage(GetCurrentProcessId());
   bool ok = Send(msg);
   Log(LPI_LVL_INFO, Utf8(msg) + " (" + why + ")" + (ok ? "" : " (PinVol isn't running)"));
}

static void OnGameEnd(const unsigned int, void*, void*)
{
   SendEnd("game end");
}

} // namespace PinVolLink

using namespace PinVolLink;

PVL_EXPORT void PinVolLinkPluginLoad(const uint32_t sessionId, const MsgPluginAPI* api)
{
   msgApi = api;
   endpointId = sessionId;
   {
      const unsigned int getLoggingApiId = msgApi->GetMsgID(LOGPI_NAMESPACE, LOGPI_MSG_GET_API);
      msgApi->BroadcastMsg(endpointId, getLoggingApiId, &loggingApi);
      msgApi->ReleaseMsgID(getLoggingApiId);
      if (loggingApi != nullptr && loggingApi->version != 1)
         loggingApi = nullptr;
   }
   msgApi->BroadcastMsg(endpointId, getVpxApiId = msgApi->GetMsgID(VPXPI_NAMESPACE, VPXPI_MSG_GET_API), &vpxApi);
   if (vpxApi == nullptr)
      Log(LPI_LVL_ERROR, "VPX API not found: this VPX build is not supported");
   msgApi->SubscribeMsg(endpointId, onGameStartId = msgApi->GetMsgID(VPXPI_NAMESPACE, VPXPI_EVT_ON_GAME_START), OnGameStart, nullptr);
   msgApi->SubscribeMsg(endpointId, onGameEndId = msgApi->GetMsgID(VPXPI_NAMESPACE, VPXPI_EVT_ON_GAME_END), OnGameEnd, nullptr);
   {
      std::lock_guard lock(mtx);
      stopping = false;
      running = false;
   }
   worker = std::thread(Worker);
   Log(LPI_LVL_INFO, "PinVolLink " PINVOLLINK_VERSION " loaded");

   // VPX loads its plugins when it starts, before it loads the table: if the command line names the table
   // (-play "<table>.vpx", as Popper starts it), tell PinVol now, so its level is set while the table loads
   // only on the first load in this VPX: VPX loads the plugins again when it goes back to its menu after a
   // table, and the command line still names the table then (a process environment variable outlives the DLL)
   earlyPath = TableFromCommandLine(std::u16string((const char16_t*)GetCommandLineW()));
   wchar_t seen[4];
   if (GetEnvironmentVariableW(L"PINVOLLINK_EARLY_SENT", seen, 4) != 0)
      earlyPath.clear();
   if (!earlyPath.empty())
   {
      SetEnvironmentVariableW(L"PINVOLLINK_EARLY_SENT", L"1");
      std::u16string msg = StartMessage(GetCurrentProcessId(), earlyPath, FileStem(earlyPath));
      {
         std::lock_guard lock(mtx);
         startMsg = msg;
         running = true;
      }
      bool ok = Send(msg);
      lastSendOk = ok;
      Log(LPI_LVL_INFO, Utf8(msg) + " (from the command line, before the table loads)" + (ok ? "" : " (PinVol isn't running yet; sent again every 5 s)"));
   }
}

PVL_EXPORT void PinVolLinkPluginUnload()
{
   SendEnd("plugin unloaded");
   {
      std::lock_guard lock(mtx);
      stopping = true;
   }
   cv.notify_all();
   if (worker.joinable())
      worker.join();
   msgApi->UnsubscribeMsg(onGameStartId, OnGameStart, nullptr);
   msgApi->UnsubscribeMsg(onGameEndId, OnGameEnd, nullptr);
   for (unsigned int id : { onGameStartId, onGameEndId, getVpxApiId })
      msgApi->ReleaseMsgID(id);
   Log(LPI_LVL_INFO, "unloaded");
   loggingApi = nullptr;
   vpxApi = nullptr;
   msgApi = nullptr;
}
