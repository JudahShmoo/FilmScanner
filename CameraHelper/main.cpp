#include <iostream>
#include <memory>
#include <cstring>
#include <libcamera/libcamera.h>

using namespace libcamera;

int main() {
    // 1. Create and start the CameraManager instance
    auto cm = std::make_unique<CameraManager>();

    int ret = cm->start();
    if (ret) {
        std::cerr << "Failed to start camera manager: " << strerror(-ret) << std::endl;
        return EXIT_FAILURE;
    }

    // 2. Check for available cameras on the host
    auto cameras = cm->cameras();
    if (cameras.empty()) {
        std::cout << "CameraManager started successfully, but no cameras were found on this system." << std::endl;
        cm->stop();
        return EXIT_SUCCESS;
    }

    std::cout << "Successfully found " << cameras.size() << " connected camera(s):" << std::endl;

    // 3. Print details of each detected camera
    for (const auto& camera : cameras) {
        std::cout << " - Camera ID: " << camera->id() << std::endl;
    }

    // 4. Clean up
    cameras.clear();
    cm->stop();
    std::cout << "libcamera test completed successfully!" << std::endl;

    return EXIT_SUCCESS;
}