using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JogoIncremental.Editor
{
    /// <summary>
    /// Salvar cenas antes de trocar de cena SEM a janela "salvar?" quando o assistente roda o setup (pedido do usuário, 2026-10-19:
    /// a janela apareceu de madrugada e travava a Unity até alguém clicar). Pelo menu, à mão, a pergunta continua (não salva por cima
    /// de edição do usuário sem ele saber). `Tools/Claude/setup.sh` liga <see cref="Automatic"/> só durante a própria chamada.
    /// O teste `SceneSaveGuardTests` barra chamar `SaveCurrentModifiedScenesIfUserWantsTo` fora daqui.
    /// </summary>
    public static class SceneSaveGuard
    {
        public const string AutomaticKey = "Jogo.Setup.Automatico";

        /// <summary>Rodando sem gente olhando (linha de comando ou setup.sh do assistente).</summary>
        public static bool Automatic
        {
            get => Application.isBatchMode || SessionState.GetBool(AutomaticKey, false);
            set => SessionState.SetBool(AutomaticKey, value);
        }

        /// <summary>Igual a <c>EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo</c>; no modo automático salva sem perguntar.</summary>
        public static bool SaveModifiedScenes()
        {
            if (!Automatic)
                return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isDirty && !string.IsNullOrEmpty(scene.path))
                    EditorSceneManager.SaveScene(scene);
            }
            return true;
        }
    }
}
