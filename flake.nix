{

  inputs = {
    nixpkgs.url = "github:nixos/nixpkgs/nixos-unstable";
  };

  outputs = inputs: {
    devShells =
      inputs.nixpkgs.legacyPackages
      |> builtins.mapAttrs (
        system: pkgs: {
          default = pkgs.mkShell {
            packages = [
              pkgs.dotnet-sdk
              pkgs.steam-run-free
            ];
            LD_LIBRARY_PATH = pkgs.lib.makeLibraryPath [
              pkgs.icu # For ilspy vscode extension
            ];
          };
        }
      );
  };
}
