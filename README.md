## Whitechapel, 1888

## Project Overview
- **University:** Politecnico di Torino
- **Course:** Virtual and Augmented Reality
- **Group:** 21
- **Team:** Linda Maltoni & Dragos Daniel Condrea

## Synopsis
Whitechapel, 1888 is an immersive historical VR documentary set in Whitechapel, London, in 1888.

The user takes on the role of a Victorian detective, exploring historical environments, examining archival documents, comparing witness testimonies and interacting
with investigative tools.

The experience combines interactive 3D environments with stylized 2D flashbacks inspired by Victorian illustrations, exploring the historical and social context of Whitechapel
and the limitations of nineteenth-century investigations.

The project focuses on immersion, historical accuracy, environmental storytelling and meaningful interactions rather than traditional gameplay mechanics.

## Assignment 0 - Pre-Production Document
https://docs.google.com/document/d/1pQAxTALemxiWNvS5AeLZWlEoZkW6V4kFPv45phpxidI/edit?tab=t.0

## Assignment 3 - Scalable Interaction System
The project implements a modular and reusable VR interaction system based on the Sense, Signal, Invoke and React architecture, using the XR Interaction Toolkit.

Two distinct interactive objects have been developed:
### Interactive Lamp
- Pull-cord interaction.
- Light activation and deactivation.
- Custom hand pose and attachment.
- Hover feedback.

### Interactive Gramophone
- Physical crank rotation controlled by the user.
- Custom hand grip and attachment.
- Stabilized hand orientation during rotation.
- Music activation after three complete turns.
- Music deactivation through reverse rotation.
- Progressive record acceleration and deceleration.
- Spatial audio support.
- Mechanical audio feedback support.
- Haptic feedback during rotation and state changes.
- Hover feedback.

Both interactions share the same event-driven architecture, allowing new interactive objects to be added without modifying the core interaction system.

### Interaction Architecture
- **Sense:** BaseSensor and specialized object sensors.
- **Signal:** ScriptableObject-based signal channels.
- **Invoke:** SignalInvoker.
- **React:** BaseReactor and object-specific reactors.

Supporting components manage hand poses, hand attachment, procedural animation, audio and haptic feedback.

## Assignment 4 - Responsive Feedback
The project extends the existing interaction system with spatial audio, physics-based behaviors and a dynamic environmental soundscape.

### Scene Setup and Testing
Please open the `OldBlockout` scene to test the implemented features.
The current placement of interactive objects and environmental elements is intended solely for demonstration and testing purposes. Their arrangement has been temporarily adjusted to facilitate access to the implemented interactions and does not reflect the final layout of the environment.

### Interactive Lamp
- Distinct activation and deactivation sounds.
- Audio feedback synchronized with the pull-cord activation threshold.

### Interactive Gramophone
- Physics-based crank rotation using Rigidbody and Hinge Joint.
- Torque-based movement, viscous resistance and rotational inertia.
- Mechanical clicks and haptic feedback synchronized with crank rotation.
- Progressive music pitch and volume adjustment based on record speed.
- Vinyl crackle synchronized with record acceleration and deceleration.

### Environmental Soundscape
- Spatialized fireplace and rain sounds.
- Dynamic horse-drawn carriage movement synchronized with audio playback.
- Randomized distant church bells.
- Low-pass filtering to simulate sound propagation through windows and walls.
- Randomized playback intervals and volume variations.

### Audio Architecture
- Centralized Audio Mixer with dedicated groups for indoor and outdoor ambience, sound effects, music and voice-over.
- Reusable audio components for dynamic environmental sounds.
- Independent audio management within interactive object prefabs.
- Configurable audio parameters through the Unity Inspector.

### Interactive Cat
- Petting interaction with either hand.
- Custom hand pose and dynamic hand attachment.
- Petting animations synchronized with hand contact.
- Spatialized purring with gradual fade-in and fade-out.
- Petting sounds based on hand movement speed.
- Dynamic haptic feedback synchronized with purring.
- Automatic reaction animation when petting ends.
- Randomized idle animations and meows.
- Sound effects synchronized with specific animations.
