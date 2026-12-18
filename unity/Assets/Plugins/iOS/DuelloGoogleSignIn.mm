// iPhone'da "Google ile Giriş": Google'ın kendi GoogleSignIn SDK'sı (CocoaPods, Codemagic'te kurulur).
// Kimlik jetonunun kitlesi (aud) Web istemcisidir; Unity Authentication'daki Google sağlayıcısı onu bekler.
// Sonuç C# tarafında Tick içinde yoklanır (Android'deki Credential Manager akışıyla aynı düzen).
#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <GoogleSignIn/GoogleSignIn.h>

extern UIViewController* UnityGetGLViewController();

static int s_state = 0;              // 0 boşta, 1 bekliyor, 2 bitti
static NSString* s_token = nil;
static NSString* s_error = nil;

static char* DuelloCopy(NSString* s)
{
    const char* c = s ? s.UTF8String : "";
    char* r = (char*)malloc(strlen(c) + 1);
    strcpy(r, c);
    return r;                        // Mono/IL2CPP string dönüşünü kendisi serbest bırakır
}

extern "C" {

void _DuelloGoogle_SignIn(const char* iosClientId, const char* webClientId)
{
    NSString* ios = [NSString stringWithUTF8String:iosClientId];
    NSString* web = [NSString stringWithUTF8String:webClientId];
    s_state = 1; s_token = nil; s_error = nil;
    dispatch_async(dispatch_get_main_queue(), ^{
        @try {
            GIDSignIn.sharedInstance.configuration = [[GIDConfiguration alloc] initWithClientID:ios serverClientID:web];
            UIViewController* vc = UnityGetGLViewController();
            if (!vc) { s_error = @"ekran yok"; s_state = 2; return; }
            [GIDSignIn.sharedInstance signInWithPresentingViewController:vc
                                                              completion:^(GIDSignInResult* result, NSError* error) {
                if (error) {
                    s_error = error.code == kGIDSignInErrorCodeCanceled ? @"Cancel" : error.localizedDescription;
                } else {
                    s_token = result.user.idToken.tokenString;
                    if (!s_token) s_error = @"jeton yok";
                }
                s_state = 2;
            }];
        } @catch (NSException* e) {
            s_error = e.reason ?: e.name; s_state = 2;
        }
    });
}

int _DuelloGoogle_State() { return s_state; }

char* _DuelloGoogle_Token() { return DuelloCopy(s_token); }

char* _DuelloGoogle_Error() { return DuelloCopy(s_error); }

void _DuelloGoogle_Reset() { s_state = 0; s_token = nil; s_error = nil; }

void _DuelloGoogle_SignOut() { [GIDSignIn.sharedInstance signOut]; }

}
