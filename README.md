
# Jack the Ripper - A Victorian Investigation

## Project Overview
- **University:** Politecnico di Torino
- **Course:** Virtual Reality
- **Group:** 29
- **Team:** Linda Maltoni & Dragos Daniel Condrea

## Synopsis
Jack the Ripper - A Victorian Investigation is an immersive historical VR documentary set in Whitechapel, London, in 1888.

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
