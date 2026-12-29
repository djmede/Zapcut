/* Compile le moteur des sous-titres (whisper.cpp, licence MIT) à partir du code officiel, à une version fixée.
   npm run moteur : il faut git, cmake et un compilateur C++ (Visual Studio Build Tools sous Windows). */
import { execFileSync } from 'child_process'; import fs from 'fs'; import path from 'path'; import { fileURLToPath } from 'url';
const VERSION = 'd1be6fde11ac6e0407606b4e42fe72d34add8037'; // v1.9.5
const racine = path.join(path.dirname(fileURLToPath(import.meta.url)), '..'), src = path.join(racine, 'moteur-src'), but = path.join(racine, 'moteur'), exe = process.platform === 'win32' ? 'whisper-cli.exe' : 'whisper-cli';
if (fs.existsSync(path.join(but, exe)) && fs.existsSync(path.join(but, 'version.txt')) && fs.readFileSync(path.join(but, 'version.txt'), 'utf8') === VERSION) { console.log('Moteur déjà prêt'); process.exit(0); }
const go = (c, a, o = {}) => execFileSync(c, a, { stdio: 'inherit', cwd: src, ...o });
fs.rmSync(src, { recursive: true, force: true }); fs.mkdirSync(src);
go('git', ['init', '-q']); go('git', ['fetch', '-q', '--depth', '1', 'https://github.com/ggml-org/whisper.cpp', VERSION]); go('git', ['checkout', '-q', 'FETCH_HEAD']);
if (execFileSync('git', ['rev-parse', 'HEAD'], { cwd: src, encoding: 'utf8' }).trim() !== VERSION) throw Error('Mauvaise version du moteur');
go('cmake', ['-B', 'b', '-DCMAKE_BUILD_TYPE=Release', '-DBUILD_SHARED_LIBS=OFF', '-DGGML_NATIVE=OFF', '-DGGML_OPENMP=OFF', '-DWHISPER_BUILD_TESTS=OFF', '-DWHISPER_BUILD_SERVER=OFF', ...(process.platform === 'win32' ? ['-DCMAKE_POLICY_DEFAULT_CMP0091=NEW', '-DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded'] : [])]);
go('cmake', ['--build', 'b', '--config', 'Release', '--target', 'whisper-cli', '--parallel', '4']);
fs.rmSync(but, { recursive: true, force: true }); fs.mkdirSync(but);
const f = [path.join(src, 'b', 'bin', 'Release', exe), path.join(src, 'b', 'bin', exe)].find(x => fs.existsSync(x)); if (!f) throw Error('Moteur introuvable après la compilation');
fs.copyFileSync(f, path.join(but, exe)); fs.chmodSync(path.join(but, exe), 0o755); fs.copyFileSync(path.join(src, 'LICENSE'), path.join(but, 'LICENCE-whisper.cpp.txt')); fs.writeFileSync(path.join(but, 'version.txt'), VERSION); console.log('Moteur prêt :', path.join(but, exe));
