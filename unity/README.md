# Düello 2.0 (Unity)

Gerçek AR: drone'lar ve kutular odada sabit durur, bombalar gerçek zeminde seker.
Vücut algılama: Google BlazePose (Unity Inference Engine). Sunucu: web sürümüyle aynı (çapraz oyun).

## İlk açılış
1. Unity Hub → Add → bu `unity` klasörü (Unity 6.7 LTS, Android + iOS modülleri).
2. Proje açılınca eksik paketler kendiliğinden kurulur (Duello > 1 - Paketleri Kur).
3. Menüden **Duello > 2 - Projeyi Ayarla** (oyuncu ayarları, ARKit/ARCore, sahne). Editör yeniden başlatmak isteyebilir.
4. Android: **Duello > 3 - Android APK**. iOS: **Duello > 5 - iOS Xcode projesi** (Codemagic derler).

Oyun sahnede nesne gerektirmez: `Boot` her sahnede `Duello` nesnesini kodla kurar.
