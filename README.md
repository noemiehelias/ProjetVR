# Différentes échelles : application VR
 
Projet du cours **LOG8704 – Développement logiciel en réalité étendue** (Automne 2026), **Groupe 4**.
 
**Équipe :** Noémie Hélias, Lucie Bertho, Emilien de la Brassinne Bonardeaux, Selamet Zamanoglu
 
Application de réalité virtuelle pour **Meta Quest 3** sur le thème « Différentes échelles ». Le joueur vit un parcours en cinq étapes d'environ 5 minutes, du minuscule à l'immense : **fourmi → souris → humain → hélicoptère → fusée**, suivi d'un écran de crédits.
 
---
 
## Scène à ouvrir et à builder
 
**Scène de départ : `SceneFourmis`** (doit être à l'index 0 dans les Build Settings).
 
Ordre des scènes du parcours :
 
| Index | Scène | Description |
|---|---|---|
| 0 | `SceneFourmis` | Le jardin vu à l'échelle d'une fourmi |
| 1 | `SceneSouris` | Le même jardin à l'échelle d'une souris |
| 2 | `SceneHumain` | Le jardin à l'échelle humaine |
| 3 | `SceneHelico` | Vol en hélicoptère au-dessus d'une ville |
| 4 | `SceneFusee` | Voyage dans le système solaire |
| 5 | `EndCredits` | Crédits de fin |
 
> **Important :** les six scènes doivent être ajoutées dans **File > Build Profiles** (ou *Build Settings*) dans l'ordre ci-dessus. Les transitions chargent la scène suivante par son nom : si une scène manque, la transition échoue.
 
Pour tester une seule scène, on peut l'ouvrir directement et lancer en Play. La transition vers la scène suivante ne fonctionnera que si les scènes sont dans les Build Settings.
 
---
 
## Appareils et environnement de test
 
- **Appareil principal : Meta Quest 3** (casque autonome, build Android), testé directement dans le casque.
- **Simulation XR de Meta** sur ordinateur utilisée par certains membres de l'équipe pour le développement.
- **Unity 6.3**
- **Meta XR SDK v207**
- Aucun test n'a été fait sur d'autres casques (Quest 2, Quest Pro) : la compatibilité n'est pas garantie.
### Note sur la simulation XR
Pour que la simulation XR de Meta fonctionne sur nos machines, il a fallu forcer Unity à utiliser l'API graphique **Vulkan** au lieu de Direct3D11 (*Project Settings > Player > Other Settings > Graphics APIs*).
 
---
 
## Lancer le projet
 
1. Cloner le dépôt et l'ouvrir avec **Unity 6.3**.
2. Attendre l'importation des assets et des packages (Meta XR SDK inclus).
3. Vérifier que les six scènes sont dans les Build Settings (voir plus haut).
4. Ouvrir `SceneFourmis`.
**Sur le Quest 3 :**
1. *File > Build Profiles* > **Android** > *Switch Platform*.
2. Activer le mode développeur sur le casque et le brancher à l'ordinateur (USB).
3. *Build and Run*.
**Avec la simulation XR :**
1. Activer la simulation Meta XR.
2. Lancer en Play depuis `SceneFourmis`.
---
 
## Commandes
 
- **Déplacement :** joystick des manettes (déplacement continu, avec vignette de confort pour limiter la cinétose).
- **Saisir un objet (grab) :** avec les manettes, sur les fromages (scènes de la souris) et les pots de fleurs (scène de l'humain).
- Une indication au départ de l'expérience (et au début des scènes qui ajoutent une fonctionnalité) rappelle les commandes.
---
 
## Déroulement de l'expérience
 
1. **Fourmi, souris, humain** : le même jardin vu à trois tailles différentes. Le joueur explore et attrape certains objets.
2. **Hélicoptère** : le joueur est dans l'hélicoptère et regarde la ville autour de lui.
3. **Fusée** : le joueur est dans la fusée et traverse le système solaire.
4. **Crédits** : écran de fin.
   
**Passer d'une scène à l'autre :** les passages se font par un **fondu au noir**. Un **rayon de lumière** indique l'endroit qui mène à la scène suivante (par exemple au-dessus de la souris dans la scène de la fourmi). Les objets que l'on peut attraper sont entourés d'**étincelles**, qui disparaissent quand on les saisit et réapparaissent quand on les lâche.
 
---
 
## Audio
 
- Sons d'ambiance propres à chaque scène.
- **Audio spatial** (Meta XR Audio) sur les souris (scènes de la fourmi et de la souris) et sur le rotor de l'hélicoptère (scène de l'humain). Ce son est généré par code.
- Pour bien l'entendre, utiliser un casque ou les haut-parleurs du Quest avec un volume suffisant.
---

 
## Crédits
 
**Assets 3D :**
- Quaternius, « 150 Lowpoly Nature Models » : https://quaternius.itch.io/150-lowpoly-nature-models
- Stealthix, « Low Poly City Assets » : https://stealthix.itch.io/low-poly-city-assets
- Reodesuxz, « Low Poly Patio Garden Furniture Pack » : https://reodesuxz.itch.io/low-poly-patio-garden-furniture-pack
- Vendel B, « Low Poly House » : https://just-gluten.itch.io/low-poly-house
- Proxy, « Customizable Planet Shaders (v1.2.1) », Unity Asset Store : https://assetstore.unity.com/packages/vfx/shaders/customizable-planet-shaders-131872
- « European Field Mouse », CGTrader : https://www.cgtrader.com/free-3d-models/animal/mammal/european-field-mouse
- GualtierisGG, « 3D Low Poly Food Assets » : https://gualtierisgg.itch.io/low-poly-food
- « Lowpoly Ant Walking », CGTrader : https://www.cgtrader.com/free-3d-models/animal/insect/lowpoly-ant-walking
**Sons et musique :**
- Pixabay, « Free Sound Effects » : https://pixabay.com/sound-effects/
- Breitbarth, « Deep In Space », Unity Asset Store : https://assetstore.unity.com/packages/audio/music/electronic/deep-in-space-88071
- J. Williams, *Fanfare and Prologue* (« Star Wars: The Rise of Skywalker »), scène EndCredits.
