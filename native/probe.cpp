// Probe für tools/valhalla_ios.sh: rechnet im iOS-Simulator über dieselbe C-Hülle wie die App.
// Aufruf: probe <valhalla.json> <anfrage.json> route|trace   -> Antwort auf stdout
#include <cstdio>
#include <cstring>
#include <fstream>
#include <iterator>
#include <string>

extern "C" {
void *walkhop_valhalla_neu(const char *);
void walkhop_valhalla_weg(void *);
char *walkhop_valhalla_route(void *, const char *);
char *walkhop_valhalla_trace(void *, const char *);
void walkhop_valhalla_frei(char *);
}

int main(int argc, char **argv) {
  if (argc != 4) return 2;
  std::ifstream datei(argv[2]);
  std::string anfrage((std::istreambuf_iterator<char>(datei)), std::istreambuf_iterator<char>());
  void *rechner = walkhop_valhalla_neu(argv[1]);
  if (!rechner) {
    std::fprintf(stderr, "Netz nicht lesbar\n");
    return 3;
  }
  bool trace = std::strcmp(argv[3], "trace") == 0;
  char *antwort = trace ? walkhop_valhalla_trace(rechner, anfrage.c_str()) : walkhop_valhalla_route(rechner, anfrage.c_str());
  if (!antwort) return 4;
  std::puts(antwort);
  walkhop_valhalla_frei(antwort);
  walkhop_valhalla_weg(rechner);
  return 0;
}
