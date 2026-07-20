#!/usr/bin/env node

const { NodeIO } = require('@gltf-transform/core');
const { ALL_EXTENSIONS } = require('@gltf-transform/extensions');

async function main() {
  const [, , input, output] = process.argv;
  if (!input || !output) {
    throw new Error('Usage: node strip-gltf-materials.cjs <input.glb> <output.glb>');
  }

  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
  const document = await io.read(input);
  const root = document.getRoot();

  for (const mesh of root.listMeshes()) {
    for (const primitive of mesh.listPrimitives()) {
      primitive.setMaterial(null);
    }
  }
  for (const material of root.listMaterials()) {
    material.dispose();
  }
  for (const texture of root.listTextures()) {
    texture.dispose();
  }
  for (const extension of root.listExtensionsUsed()) {
    extension.dispose();
  }

  await io.write(output, document);
}

main().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
