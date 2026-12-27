// Kleine C-Hülle um valhalla-mobile (MIT, github.com/Rallista/valhalla-mobile), damit C# den
// Routenrechner per DllImport("__Internal") aufrufen kann. Die Bibliothek selbst bietet nur
// C++-Funktionen mit std::string; deren Rückgabe kann .NET nicht übernehmen.
//
// Gebaut von tools/valhalla_ios.sh. Aufrufe eines Rechners müssen nacheinander laufen (das sichert
// Platforms/iOS/ValhallaGeraet.cs). Fehler der Anfrage kommen als JSON {"code":…,"message":…} zurück.
#include <include/main.h>

#include <cstdlib>
#include <cstring>
#include <string>

namespace {

char *kopie(const std::string &text) {
  char *aus = static_cast<char *>(std::malloc(text.size() + 1));
  if (aus) std::memcpy(aus, text.c_str(), text.size() + 1);
  return aus;
}

} // namespace

extern "C" {

// NULL, wenn Konfiguration oder Kacheln nicht lesbar sind.
void *walkhop_valhalla_neu(const char *konfig_pfad) {
  try {
    return create_valhalla_actor(konfig_pfad, nullptr);
  } catch (...) {
    return nullptr;
  }
}

void walkhop_valhalla_weg(void *rechner) {
  if (rechner) delete_valhalla_actor(rechner);
}

// Ergebnis mit walkhop_valhalla_frei freigeben.
char *walkhop_valhalla_route(void *rechner, const char *anfrage) {
  try {
    return kopie(route(anfrage, rechner));
  } catch (...) {
    return nullptr;
  }
}

char *walkhop_valhalla_trace(void *rechner, const char *anfrage) {
  try {
    return kopie(trace_route(anfrage, rechner));
  } catch (...) {
    return nullptr;
  }
}

void walkhop_valhalla_frei(char *text) { std::free(text); }

} // extern "C"
